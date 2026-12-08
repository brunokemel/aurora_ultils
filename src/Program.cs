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

[assembly: AssemblyTitle("Aurora Dock")]
[assembly: AssemblyDescription("Dock personalizável para Windows")]
[assembly: AssemblyCompany("Aurora Dock")]
[assembly: AssemblyVersion("2.5.0.0")]
[assembly: AssemblyFileVersion("2.5.0.0")]

namespace AuroraDock
{
    public static partial class Program
    {
        static string DataDirectory;
        static bool testing;
        // WPF, diálogos e interoperabilidade de shell exigem a thread principal em STA.
        [STAThread]
        /// <summary>Seleciona modo de execução, isola os dados de teste e inicia uma única instância por usuário.</summary>
        public static int Main(string[] args)
        {
            testing = args.Contains("--self-test") || args.Contains("--preview") || args.Contains("--shell-smoke-test") || args.Contains("--shell-crash-owner");
            int dataIndex = Array.IndexOf(args, "--data-dir");
            if (testing && (dataIndex < 0 || dataIndex + 1 >= args.Length)) return 2;
            DataDirectory = dataIndex >= 0 && dataIndex + 1 < args.Length ? Path.GetFullPath(args[dataIndex + 1]) : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AuroraDock");
            try
            {
                if (args.Length >= 3 && args[0] == "--watchdog")
                { DataDirectory = Path.GetDirectoryName(Path.GetFullPath(args[1])); return TaskbarRecovery.Watch(args[1], args[2]); }
                if (args.Contains("--shell-smoke-test")) return VerifyShell(false);
                if (args.Contains("--shell-crash-owner")) return VerifyShell(true);
                if (testing) return Verify(args.Contains("--self-test"));
                if (args.Contains("--restore-taskbar")) { TaskbarRecovery.EmergencyRestore(DataDirectory); return 0; }
                bool created;
                using (var single = new Mutex(true, @"Local\AuroraDock-" + System.Security.Principal.WindowsIdentity.GetCurrent().User.Value, out created))
                {
                    if (!created) { MessageBox.Show("O Aurora Dock já está aberto. Use Configurações no menu do ícone na bandeja. Ctrl + Alt + D ativa ou pausa a doca.", "Aurora Dock"); return 0; }
                    TaskbarRecovery.RecoverStale(DataDirectory);
                    AppDomain.CurrentDomain.UnhandledException += delegate { RestoreOnExit(); };
                    AppDomain.CurrentDomain.ProcessExit += delegate { RestoreOnExit(); };
                    var store = new ConfigStore(DataDirectory); DockConfig config = store.Load();
                    var application = CreateApplication();
                    var dock = new DockWindow(config, store, false);
                    application.DispatcherUnhandledException += delegate(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
                    { dock.RestoreShell(); Log(e.Exception); MessageBox.Show("O Aurora encontrou um erro e será fechado. Detalhes em:\n" + Path.Combine(DataDirectory, "error.log"), "Aurora Dock"); e.Handled = true; application.Shutdown(1); };
                    string startupWarning = null;
                    try { Startup.Set(config.StartWithWindows); }
                    catch (Exception e)
                    {
                        if (!(e is UnauthorizedAccessException) && !(e is System.Security.SecurityException) && !(e is IOException)) throw;
                        startupWarning = "Não foi possível configurar a inicialização automática. Você pode tentar em Sistema, nas configurações do dock.";
                    }
                    store.Save(config);
                    dock.Loaded += delegate
                    {
                        if (store.Warning != null) MessageBox.Show(store.Warning, "Aurora Dock");
                        if (startupWarning != null) MessageBox.Show(startupWarning, "Aurora Dock");
                        if (args.Contains("--settings")) dock.OpenSettings();
                    };
                    application.Run(dock); return 0;
                }
            }
            catch (Exception e)
            {
                Log(e);
                if (!testing) MessageBox.Show("Não foi possível iniciar o Aurora Dock.\n" + e.Message, "Aurora Dock", MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
        }

        // Recuperação de melhor esforço; o guardião externo cobre encerramentos que não executam este callback.
        static void RestoreOnExit()
        {
            try { if (!testing && File.Exists(TaskbarRecovery.FilePath(DataDirectory))) TaskbarRecovery.EmergencyRestore(DataDirectory); }
            catch (Exception e) { Log(e); }
        }

        /// <summary>Carrega o tema embutido antes de construir qualquer janela.</summary>
        static Application CreateApplication()
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Aurora.Theme.xaml"))
            using (var reader = XmlReader.Create(stream)) app.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(reader));
            return app;
        }
        /// <summary>Grava diagnósticos no diretório de dados selecionado para esta execução.</summary>
        internal static void Log(Exception exception)
        {
            try { Directory.CreateDirectory(DataDirectory); File.AppendAllText(Path.Combine(DataDirectory, "error.log"), DateTime.Now.ToString("s") + " " + exception + Environment.NewLine); }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }
}
