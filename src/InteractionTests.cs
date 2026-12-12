using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

namespace AuroraDock
{
    internal static class InteractionTests
    {
        static byte[] Link(string directory, string name, string target, string arguments)
        {
            object value = AppDestinations.CreateLink();
            try
            {
                var link = (AppDestinations.ILink)value;
                link.SetPath(target); link.SetArguments(arguments); link.SetDescription(name); link.SetWorkingDirectory(directory);
                string file = Path.Combine(directory, name + ".lnk"); ((IPersistFile)value).Save(file, true); return File.ReadAllBytes(file);
            }
            finally { Marshal.ReleaseComObject(value); }
        }
        internal static void Run(string root, Action<bool, string> check)
        {
            string directory = Path.Combine(root, "interaction-tests"); Directory.CreateDirectory(directory);
            string executable = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            byte[] first = Link(directory, "Projeto recente", executable, "\"C:\\Projeto com espaços\" --new-window");
            byte[] second = Link(directory, "Nova janela", executable, "--new-window");
            // A custom list contains a header, multiple embedded links, and category footers.
            byte[] published = new byte[] { 2, 0, 0, 0, 1, 0, 0, 0 }.Concat(first)
                .Concat(new byte[] { 171, 251, 191, 186 }).Concat(second).ToArray();
            var entries = AppDestinations.ReadCustom(published, executable);
            check(entries.Count == 2 && entries[0].Title == "Projeto recente" && entries[1].Title == "Nova janela",
                "Jump List lê projetos e tarefas publicados em atalhos Shell reais");
            check(entries[0].Arguments == "\"C:\\Projeto com espaços\" --new-window" && entries[0].WorkingDirectory.TrimEnd('\\') == directory.TrimEnd('\\'),
                "Jump List preserva argumentos, espaços e diretório de trabalho");
            check(AppDestinations.ReadCustom(published, @"C:\outro.exe").Count == 0,
                "Jump List ignora entradas de outro aplicativo");
            check(AppDestinations.ReadCustom(first.Take(60).ToArray(), executable).Count == 0 && AppDestinations.ReadCustom(new byte[90], executable).Count == 0,
                "Jump List tolera dados truncados e ausência de atalhos");
            check(String.Equals(AppDestinations.ResolveTarget(Path.Combine(directory, "Projeto recente.lnk")), executable, StringComparison.OrdinalIgnoreCase),
                "atalho fixado resolve executável para associar janelas abertas");
            check(Native.AutomationCommand("chrome.exe --enable-automation")
                && Native.AutomationCommand("msedge.exe --remote-debugging-pipe")
                && Native.AutomationCommand("firefox.exe -marionette")
                && !Native.AutomationCommand("chrome.exe --profile-directory=Default"),
                "navegadores de automação são separados sem alterar perfis comuns");
            check(Native.WindowGroup(new OpenWindow { Path = "chrome.exe", ProcessId = 1, Automated = true })
                != Native.WindowGroup(new OpenWindow { Path = "chrome.exe", ProcessId = 2, Automated = true })
                && Native.WindowGroup(new OpenWindow { Path = "chrome.exe", ProcessId = 1 })
                == Native.WindowGroup(new OpenWindow { Path = "chrome.exe", ProcessId = 2 }),
                "sessões RPA têm grupos próprios e janelas comuns continuam agrupadas");
            var target = new Window { Title = "Aurora isolated preview test", Width = 320, Height = 200,
                ShowInTaskbar = false, ShowActivated = false, Content = new TextBlock { Text = "Prévia de teste" } };
            WindowPreviews preview = null;
            try
            {
                target.Show(); IntPtr handle = new WindowInteropHelper(target).Handle;
                preview = new WindowPreviews(new System.Collections.Generic.List<OpenWindow>
                    { new OpenWindow { Handle = handle, Title = target.Title } }, 0, 1, delegate { });
                bool selected = false; preview.SelectWindow = delegate(OpenWindow item) { selected = item.Handle == handle; };
                preview.Show(); preview.UpdateLayout();
                var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,
                    new Action(delegate { frame.Continue = false; })); Dispatcher.PushFrame(frame);
                check(Native.IsToolWindow(preview) && preview.ActualWidth > 200 && preview.ActualHeight > 126,
                    "prévia nativa DWM cria janela utilitária com controles de seleção e fechamento (" + Native.IsToolWindow(preview) + ", " + preview.ActualWidth + " x " + preview.ActualHeight + ")");
                var border = (Border)preview.Content; var content = (StackPanel)border.Child;
                var row = (StackPanel)content.Children[0]; var column = (StackPanel)row.Children[0];
                ((Button)column.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                check(selected && !preview.IsVisible, "seleção da prévia entrega a janela correta e fecha o painel");
                bool closeRequested = false;
                System.ComponentModel.CancelEventHandler preventClose = delegate(object sender, System.ComponentModel.CancelEventArgs e)
                { closeRequested = true; e.Cancel = true; };
                target.Closing += preventClose;
                preview = new WindowPreviews(new System.Collections.Generic.List<OpenWindow>
                    { new OpenWindow { Handle = handle, Title = target.Title } }, 0, 1, delegate { });
                preview.Show(); preview.UpdateLayout();
                border = (Border)preview.Content; content = (StackPanel)border.Child;
                row = (StackPanel)content.Children[0]; column = (StackPanel)row.Children[0];
                var heading = (DockPanel)column.Children[0];
                ((Button)heading.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,
                    new Action(delegate { frame.Continue = false; })); Dispatcher.PushFrame(frame);
                check(closeRequested && target.IsVisible && preview.IsVisible,
                    "fechar prévia envia WM_CLOSE e respeita cancelamento do aplicativo");
                target.Closing -= preventClose;
                preview.Close();
                var remainingWindow = new Window { Title = "Aurora second preview test", Width = 240, Height = 160, ShowInTaskbar = false };
                try
                {
                    remainingWindow.Show();
                    preview = new WindowPreviews(new System.Collections.Generic.List<OpenWindow>
                    {
                        new OpenWindow { Handle = handle, Title = target.Title },
                        new OpenWindow { Handle = new WindowInteropHelper(remainingWindow).Handle, Title = remainingWindow.Title }
                    }, 0, 1, delegate { });
                    preview.Show(); preview.UpdateLayout();
                    content = (StackPanel)((Border)preview.Content).Child;
                    row = (StackPanel)content.Children[0]; column = (StackPanel)row.Children[0];
                    ((Button)((DockPanel)column.Children[0]).Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    frame = new DispatcherFrame();
                    var wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
                    wait.Tick += delegate { wait.Stop(); frame.Continue = false; }; wait.Start(); Dispatcher.PushFrame(frame);
                    check(!target.IsVisible && remainingWindow.IsVisible && preview.IsVisible && row.Children.Count == 1,
                        "fechar uma janela remove apenas sua prévia e preserva as outras para novos cliques");
                    ((Button)content.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    check(!preview.IsVisible && remainingWindow.IsVisible, "X do painel dispensa prévias sem fechar aplicativos");
                }
                finally { remainingWindow.Close(); }
            }
            finally { if (preview != null && preview.IsVisible) preview.Close(); target.Close(); }
        }
    }
}
