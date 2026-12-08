using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml;

namespace AuroraDock
{
    // Verificações e capturas só são executadas pelos modos explícitos de teste/prévia.
    public static partial class Program
    {
        static readonly List<string> checks = new List<string>();
        static void Check(bool condition, string label)
        { if (!condition) throw new InvalidOperationException("Falhou: " + label); checks.Add("PASS " + label); }

        static int VerifyShell(bool crashOwner)
        {
            Directory.CreateDirectory(DataDirectory);
            if (!TaskbarApi.Available) throw new InvalidOperationException("Teste nativo indisponível: a barra do Explorer não está acessível nesta área de trabalho. Execute o teste na sessão normal do Windows.");
            bool created = true; Mutex single = null;
            if (!crashOwner)
            {
                single = new Mutex(true, @"Local\AuroraDock-" + System.Security.Principal.WindowsIdentity.GetCurrent().User.Value, out created);
                if (!created) { single.Dispose(); throw new InvalidOperationException("Feche a instância atual do Aurora antes da verificação nativa."); }
            }
            var before = new ShellRecoveryState { OriginalState = TaskbarApi.State(), OriginalVisible = TaskbarApi.PrimaryVisible() };
            int beforeBottom = TaskbarApi.WorkAreaBottom();
            var app = CreateApplication();
            var config = DockConfig.Defaults(); config.StartWithWindows = false;
            var dock = new DockWindow(config, new ConfigStore(DataDirectory), false) { SuppressDialogs = true };
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
            Exception failure = null; int stage = 0;
            app.DispatcherUnhandledException += delegate(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
            { failure = e.Exception; e.Handled = true; timer.Stop(); dock.RestoreShell(); dock.Close(); };
            dock.Loaded += delegate
            {
                if (crashOwner)
                {
                    if (!dock.ReplacementActive) throw new InvalidOperationException("Substituição não ativada no processo de teste.");
                    File.WriteAllText(Path.Combine(DataDirectory, "owner-ready.txt"), "ready");
                }
                else timer.Start();
            };
            timer.Tick += delegate
            {
                try
                {
                    if (stage++ == 0)
                    {
                        Check(dock.ReplacementActive && !TaskbarApi.PrimaryVisible(), "integração real: barra original ocultada");
                        Check(TaskbarApi.WorkAreaBottom() <= System.Windows.Forms.Screen.PrimaryScreen.Bounds.Bottom - 60, "integração real: AppBar reservou espaço para janelas");
                        Capture((FrameworkElement)dock.Content, Math.Max(1, dock.ActualWidth), dock.ExpandedHeight, "native-dock.png", false);
                        dock.ShowNativeTray();
                    }
                    else
                    {
                        Check(TaskbarApi.PrimaryVisible() && dock.Opacity == 0, "integração real: bandeja original acessível temporariamente");
                        timer.Stop(); dock.Close();
                    }
                }
                catch (Exception e) { failure = e; timer.Stop(); dock.RestoreShell(); dock.Close(); }
            };
            try
            {
                app.Run(dock);
                if (failure != null) throw failure;
                if (crashOwner) return 0;
                Check(TaskbarApi.State() == before.OriginalState && TaskbarApi.PrimaryVisible() == before.OriginalVisible && TaskbarApi.WorkAreaBottom() == beforeBottom,
                    "integração real: saída restaurou barra, preferências e área de trabalho");
                string crashDirectory = Path.Combine(DataDirectory, "crash-owner"); Directory.CreateDirectory(crashDirectory);
                string ready = Path.Combine(crashDirectory, "owner-ready.txt"); if (File.Exists(ready)) File.Delete(ready);
                var info = new System.Diagnostics.ProcessStartInfo(Assembly.GetExecutingAssembly().Location,
                    "--shell-crash-owner --data-dir \"" + crashDirectory + "\"") { UseShellExecute = false, CreateNoWindow = true, WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden };
                using (var owner = System.Diagnostics.Process.Start(info))
                {
                    try
                    {
                        var deadline = System.Diagnostics.Stopwatch.StartNew();
                        while (!File.Exists(ready) && deadline.ElapsedMilliseconds < 8000) if (owner.WaitForExit(40)) break;
                        Check(File.Exists(ready) && !TaskbarApi.PrimaryVisible(), "integração real: processo isolado assumiu a barra");
                        owner.Kill(); owner.WaitForExit(2000);
                        deadline.Restart();
                        while (File.Exists(TaskbarRecovery.FilePath(crashDirectory)) && deadline.ElapsedMilliseconds < 5000) Thread.Sleep(40);
                        Check(!File.Exists(TaskbarRecovery.FilePath(crashDirectory)) && TaskbarApi.State() == before.OriginalState
                            && TaskbarApi.PrimaryVisible() == before.OriginalVisible && TaskbarApi.WorkAreaBottom() == beforeBottom,
                            "integração real: guardião restaurou o Windows após encerramento forçado");
                    }
                    finally
                    {
                        if (!owner.HasExited) { owner.Kill(); owner.WaitForExit(2000); }
                        if (File.Exists(TaskbarRecovery.FilePath(crashDirectory))) TaskbarRecovery.EmergencyRestore(crashDirectory);
                    }
                }
                File.WriteAllLines(Path.Combine(DataDirectory, "shell-integration.txt"), checks.Concat(new[] { "RESULT OK" })); return 0;
            }
            finally
            {
                timer.Stop(); dock.RestoreShell();
                if (!crashOwner) { TaskbarApi.RestoreSnapshot(before); if (single != null) single.Dispose(); }
            }
        }

        static int Verify(bool tests)
        {
            Directory.CreateDirectory(DataDirectory);
            var app = CreateApplication();
            // Isolated test windows may close before the dock is created.
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            string startupBefore = Startup.CurrentCommand();
            uint taskbarStateBefore = TaskbarApi.State(); bool taskbarVisibleBefore = TaskbarApi.PrimaryVisible();
            var config = DockConfig.Defaults(); config.ShowRunning = false;
            var store = new ConfigStore(Path.Combine(DataDirectory, "preview-data"));
            if (tests)
            {
                var isolated = new ConfigStore(Path.Combine(DataDirectory, "test-" + Guid.NewGuid().ToString("N")));
                Check(config.Profiles.Count == 3 && config.Profiles.All(p => p.Apps.Count >= 4), "três ambientes com atalhos válidos");
                config.IconSize = 500; config.Opacity = double.NaN; config.FocusMinutes = -10; config.ActiveProfile = 500;
                config.Profiles[0].Accent = "invalid"; config.Normalize();
                Check(config.IconSize == 58 && config.Opacity == .92 && config.FocusMinutes == 1 && config.ActiveProfile == 2 && config.Profiles[0].Accent == "#A3C7FF", "configurações inválidas normalizadas");
                config = DockConfig.Defaults(); config.Profiles[0].Name = "Produção & revisão";
                isolated.Save(config); var loaded = isolated.Load();
                Check(loaded.Profiles[0].Name == "Produção & revisão" && loaded.Profiles[0].Apps[0].Target == config.Profiles[0].Apps[0].Target, "persistência XML preserva acentos, perfis e caminhos");
                loaded.ActiveProfile = 1; isolated.Save(loaded);
                Check(isolated.Load().ActiveProfile == 1 && File.Exists(isolated.FilePath + ".bak"), "substituição atômica cria backup e mantém alterações");
                File.WriteAllText(isolated.FilePath, "<arquivo-inválido>");
                Check(isolated.Load().Profiles.Count == 3 && isolated.Warning != null && Directory.GetFiles(isolated.DirectoryPath, "*.recovery-*").Length == 1, "configuração corrompida é preservada e recuperada");
                var timer = new FocusTimer(25); var now = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
                timer.Toggle(now); timer.Tick(now.AddSeconds(10)); Check(timer.Display == "24:50", "Pomodoro desconta tempo real");
                timer.Toggle(now.AddSeconds(15)); timer.Tick(now.AddMinutes(4)); Check(!timer.Running && timer.Display == "24:45", "pausa mantém o tempo restante");
                timer.Toggle(now.AddMinutes(4)); Check(timer.Tick(now.AddMinutes(30)) && !timer.Running && timer.Display == "00:00", "fim de sessão sinalizado uma vez");
                Check(!timer.Tick(now.AddMinutes(31)), "fim da sessão não se repete");
                timer.Reset(120); Check(timer.Display == "120:00", "sessões longas exibem minutos completos");
                timer.Reset(1); timer.Toggle(now); timer.Toggle(now.AddMinutes(2));
                Check(!timer.Running && timer.RemainingSeconds == 0, "pausar após o prazo mantém a sessão concluída");
                timer.Toggle(now.AddMinutes(3)); Check(timer.Running && timer.Display == "01:00", "nova sessão pode iniciar após a conclusão");
                Check(Startup.CommandFor(@"C:\Meus aplicativos\AuroraDock.exe") == "\"C:\\Meus aplicativos\\AuroraDock.exe\"", "inicialização protege caminhos com espaços");
                Check(Native.Windows() != null, "enumeração de janelas Win32 disponível");
                Check(Native.IconFor(config.Profiles[0].Apps[0].Target) != null, "ícone nativo extraído do Explorador");
                checks.Add("INFO energia: " + Native.Battery());
                ShellTests.Run(DataDirectory, Check);
                InteractionTests.Run(DataDirectory, Check);
                UxTests.Run(DataDirectory, Check);
                config = DockConfig.Defaults(); config.ShowRunning = false;
            }
            var dock = new DockWindow(config, store, true);
            new System.Windows.Interop.WindowInteropHelper(dock).EnsureHandle();
            if (tests) Check(Native.IsToolWindow(dock), "janela nativa criada fora do Alt+Tab");
            Capture((FrameworkElement)dock.Content, 1160, dock.ExpandedHeight, "dock-dark.png", true);
            var settings = new SettingsWindow(dock);
            Capture((FrameworkElement)settings.Content, 980, 692, "settings.png", false);
            settings.SelectPage(1); Capture((FrameworkElement)settings.Content, 980, 692, "settings-apps.png", false);
            settings.SelectPage(2); Capture((FrameworkElement)settings.Content, 980, 692, "settings-widgets.png", false);
            settings.SelectPage(3); Capture((FrameworkElement)settings.Content, 980, 692, "settings-system.png", false);
            settings.SelectPage(0);
            if (tests)
            {
                string first = config.Profiles[0].Name; FocusTimer currentTimer = dock.Pomodoro; dock.SwitchProfile(1);
                Check(config.ActiveProfile == 1, "troca de ambiente atualiza dock e persistência");
                Check(Object.ReferenceEquals(currentTimer, dock.Pomodoro), "troca de ambiente preserva a sessão de foco");
                dock.SwitchProfile(-1); Check(config.Profiles[config.ActiveProfile].Name == first, "retorno ao ambiente anterior");
                int count = config.Profiles[0].Apps.Count;
                string extra = Path.Combine(DataDirectory, "Atalho de teste.txt"); File.WriteAllText(extra, "Aurora Dock");
                dock.AddPaths(new[] { extra, extra }); Check(config.Profiles[0].Apps.Count == count + 1, "arrastar atalhos evita duplicatas");
                DockApp added = config.Profiles[0].Apps.Last(); dock.MoveApp(added, -1);
                Check(config.Profiles[0].Apps[count - 1] == added && store.Load().Profiles[0].Apps[count - 1].Target == extra, "reordenação de atalhos é persistida");
                Check(settings.Apply(), "configurações aplicadas à interface sem registro em modo de teste");
                dock.CollapseDock(); Check(dock.Height == 12, "dock recolhido mantém área de reativação");
                dock.Reveal(); Check(dock.Height == dock.ExpandedHeight, "dock reaparece com sua altura original");
                var menu = dock.CreateMoreMenu();
                Check(menu.Items.OfType<MenuItem>().Any(m => m.Header.ToString().Contains("foco")) && menu.Items.OfType<MenuItem>().Any(m => m.Header.ToString().Contains("Bandeja original")), "menu compacto preserva widgets e acesso à bandeja");
                config.Profiles[0].Apps.Remove(added); dock.SetProfile(0);
            }
            config.LightTheme = true; dock.Build(); Capture((FrameworkElement)dock.Content, 1160, dock.ExpandedHeight, "dock-light.png", true);
            Capture((FrameworkElement)settings.Content, 980, 692, "settings-light.png", false);
            config.LightTheme = false; config.ActiveProfile = 1; dock.Build(); Capture((FrameworkElement)dock.Content, 1160, dock.ExpandedHeight, "dock-study.png", true);
            config.MinimalMode = false; dock.Build(); Capture((FrameworkElement)dock.Content, 1160, dock.ExpandedHeight, "dock-expanded.png", true);
            config.VividWidgets = true; dock.Build(); Capture((FrameworkElement)dock.Content, 1160, dock.ExpandedHeight, "dock-vivid.png", true);
            if (tests)
            {
                Check(File.Exists(Path.Combine(DataDirectory, "settings.png")), "WPF renderizou dock e janela de configurações");
                Check(Startup.CurrentCommand() == startupBefore, "verificação não alterou a inicialização no registro");
                Check(TaskbarApi.State() == taskbarStateBefore && TaskbarApi.PrimaryVisible() == taskbarVisibleBefore, "testes preservaram estado e visibilidade da barra nativa");
            }
            File.WriteAllLines(Path.Combine(DataDirectory, "verification.txt"), checks.Concat(new[] { "RESULT OK", "Pré-visualizações geradas. Registro, inicialização automática e barra original não foram alterados." }));
            settings.Close(); dock.Close(); app.Shutdown(); return 0;
        }

        internal static void Capture(FrameworkElement element, double width, double height, string name, bool fit)
        {
            element.Measure(new Size(width, height));
            if (fit) width = Math.Min(width, Math.Ceiling(element.DesiredSize.Width));
            width = Math.Max(1, width);
            element.Arrange(new Rect(0, 0, width, height)); element.UpdateLayout();
            var bitmap = new RenderTargetBitmap((int)Math.Ceiling(width), (int)Math.Ceiling(height), 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(element); var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var stream = File.Create(Path.Combine(DataDirectory, name))) encoder.Save(stream);
        }
    }
}
