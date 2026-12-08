using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AuroraDock
{
    /// <summary>Atalho serializável: destino, nome e aparência do ícone.</summary>
    public class DockApp
    {
        public string Name { get; set; }
        public string Target { get; set; }
        public string Glyph { get; set; }
        public string Color { get; set; }
        public DockApp() { Glyph = "\uE8A5"; Color = "#84A7FF"; }
        public DockApp(string name, string target, string glyph, string color)
        { Name = name; Target = target; Glyph = glyph; Color = color; }
    }

    /// <summary>Ambiente com sua própria lista ordenada de atalhos.</summary>
    public class DockProfile
    {
        public string Name { get; set; }
        public string Accent { get; set; }
        public List<DockApp> Apps { get; set; }
        public DockProfile() { Apps = new List<DockApp>(); }
    }

    /// <summary>Preferências persistidas; Normalize aplica limites e compatibilidade com arquivos anteriores.</summary>
    public class DockConfig
    {
        public int ActiveProfile { get; set; }
        public int IconSize { get; set; }
        public double Opacity { get; set; }
        public string DockColor { get; set; }
        public bool LightTheme { get; set; }
        public bool VividWidgets { get; set; }
        public bool MinimalMode { get; set; }
        public bool ReplaceTaskbar { get; set; }
        public bool Magnify { get; set; }
        public bool AutoHide { get; set; }
        public int InteractionVersion { get; set; }
        public bool StartWithWindows { get; set; }
        public bool ShowClock { get; set; }
        public bool ShowPomodoro { get; set; }
        public bool ShowBattery { get; set; }
        public bool ShowRunning { get; set; }
        public int FocusMinutes { get; set; }
        public List<DockProfile> Profiles { get; set; }
        public DockConfig()
        {
            IconSize = 36; Opacity = .88; MinimalMode = true; ReplaceTaskbar = true; Magnify = true; StartWithWindows = true; AutoHide = true;
            ShowClock = true; ShowPomodoro = true; ShowBattery = true; ShowRunning = true;
            FocusMinutes = 25; Profiles = new List<DockProfile>();
        }

        /// <summary>Corrige valores ausentes ou fora dos limites antes de usar ou salvar as preferências.</summary>
        public void Normalize()
        {
            // Migrate once; subsequent changes to AutoHide remain the user's choice.
            if (InteractionVersion < 2) { AutoHide = true; InteractionVersion = 2; }
            IconSize = Math.Max(30, Math.Min(58, IconSize));
            Opacity = double.IsNaN(Opacity) || double.IsInfinity(Opacity) ? .92 : Math.Max(.45, Math.Min(1, Opacity));
            string normalized;
            DockColor = DockPalette.TryNormalize(DockColor, out normalized) ? normalized : "";
            FocusMinutes = Math.Max(1, Math.Min(120, FocusMinutes));
            if (Profiles == null || Profiles.Count == 0) Profiles = Defaults().Profiles;
            Profiles = Profiles.Where(p => p != null).Take(12).ToList();
            if (Profiles.Count == 0) Profiles = Defaults().Profiles;
            foreach (DockProfile p in Profiles)
            {
                if (String.IsNullOrWhiteSpace(p.Name)) p.Name = "Meu ambiente";
                if (!ValidColor(p.Accent)) p.Accent = "#A3C7FF";
                if (p.Apps == null) p.Apps = new List<DockApp>();
                p.Apps = p.Apps.Where(a => a != null && !String.IsNullOrWhiteSpace(a.Target)).Take(40).ToList();
                foreach (DockApp a in p.Apps)
                {
                    if (String.IsNullOrWhiteSpace(a.Name)) a.Name = Path.GetFileNameWithoutExtension(a.Target);
                    if (String.IsNullOrEmpty(a.Glyph)) a.Glyph = "\uE8A5";
                    if (!ValidColor(a.Color)) a.Color = "#84A7FF";
                }
            }
            ActiveProfile = Math.Max(0, Math.Min(Profiles.Count - 1, ActiveProfile));
        }

        static bool ValidColor(string value)
        { return value != null && System.Text.RegularExpressions.Regex.IsMatch(value, "^#[0-9a-fA-F]{6}$"); }

        /// <summary>Cria ambientes iniciais usando pastas e aplicativos encontrados neste computador.</summary>
        public static DockConfig Defaults()
        {
            DockConfig c = new DockConfig();
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            DockApp files = new DockApp("Explorador", Path.Combine(windows, "explorer.exe"), "\uE8B7", "#F7C968");
            DockApp browser = new DockApp("Navegador", "https://www.bing.com", "\uE774", "#63C9F1");
            string edge = FindFile(@"%ProgramFiles(x86)%\Microsoft\Edge\Application\msedge.exe", @"%ProgramFiles%\Microsoft\Edge\Application\msedge.exe");
            if (edge != null) browser = new DockApp("Microsoft Edge", edge, "\uE774", "#63C9F1");
            DockApp settings = new DockApp("Configurações do Windows", "ms-settings:", "\uE713", "#B8C1D4");
            DockApp notes = new DockApp("Bloco de Notas", Path.Combine(windows, "notepad.exe"), "\uE70B", "#A6BBFF");
            DockApp downloads = new DockApp("Downloads", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"), "\uE896", "#77DFB5");
            DockProfile work = new DockProfile { Name = "Trabalho", Accent = "#A3C7FF" };
            work.Apps.AddRange(new[] { files, browser, notes, downloads });
            string chrome = FindFile(@"%ProgramFiles%\Google\Chrome\Application\chrome.exe", @"%ProgramFiles(x86)%\Google\Chrome\Application\chrome.exe", Path.Combine(local, @"Google\Chrome\Application\chrome.exe"));
            if (chrome != null) work.Apps[1] = new DockApp("Google Chrome", chrome, "\uE774", "#F2B75B");
            string code = FindFile(Path.Combine(local, @"Programs\Microsoft VS Code\Code.exe"), @"%ProgramFiles%\Microsoft VS Code\Code.exe");
            if (code != null) work.Apps.Insert(3, new DockApp("Visual Studio Code", code, "\uE943", "#73BCF5"));
            DockProfile study = new DockProfile { Name = "Estudo", Accent = "#C4B5FD" };
            study.Apps.AddRange(new[] { files, browser, notes, new DockApp("Calculadora", "calculator:", "\uE8EF", "#C4B5FD"), downloads });
            DockProfile relax = new DockProfile { Name = "Pessoal", Accent = "#77DFB5" };
            relax.Apps.AddRange(new[] { files, browser, new DockApp("Música", Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "\uE8D6", "#77DFB5"), new DockApp("Imagens", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "\uEB9F", "#F8B5CA"), settings });
            c.Profiles.AddRange(new[] { work, study, relax });
            return c;
        }

        static string FindFile(params string[] paths)
        { return paths.Select(Environment.ExpandEnvironmentVariables).FirstOrDefault(File.Exists); }
    }

}
