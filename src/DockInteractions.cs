using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

namespace AuroraDock
{
    public partial class DockWindow
    {
        WindowPreviews windowPreviews;
        AppVisual previewOwner;
        DispatcherTimer previewDelay, previewDismiss;
        List<OpenWindow> AppWindows(AppVisual item)
        {
            var matches = windows.Where(w => item.Window != null
                ? String.Equals(Native.WindowGroup(item.Window), Native.WindowGroup(w), StringComparison.OrdinalIgnoreCase)
                : Match(item.App, w)).ToList();
            if (matches.Count == 0 && item.Window != null) matches.Add(item.Window);
            return matches;
        }
        void QueuePreviews(AppVisual item)
        {
            if (IsPreview || !DockActive || openMenus > 0) return;
            if (previewDismiss != null) previewDismiss.Stop();
            if (previewOwner == item && windowPreviews != null) return;
            ClosePreviews(); previewOwner = item;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            previewDelay = timer;
            timer.Tick += delegate { timer.Stop(); if (previewDelay == timer && item.Button.IsMouseOver) OpenPreviews(item); };
            timer.Start();
        }
        void QueuePreviewDismiss()
        {
            if (previewDelay != null) previewDelay.Stop();
            if (previewDismiss == null)
            {
                previewDismiss = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
                previewDismiss.Tick += delegate
                {
                    previewDismiss.Stop();
                    if ((windowPreviews == null || !windowPreviews.IsMouseOver) && (previewOwner == null || !previewOwner.Button.IsMouseOver)) ClosePreviews();
                };
            }
            previewDismiss.Stop(); previewDismiss.Start();
        }
        void ClosePreviews()
        {
            if (previewDelay != null) { previewDelay.Stop(); previewDelay = null; }
            if (previewDismiss != null) previewDismiss.Stop();
            var old = windowPreviews; windowPreviews = null; previewOwner = null;
            if (old != null) old.Close();
        }
        void OpenPreviews(AppVisual item, int page = 0)
        {
            var matches = AppWindows(item); if (matches.Count == 0) return;
            ClosePreviews(); CloseTip(); previewOwner = item;
            int capacity = Math.Max(1, (int)(SystemParameters.WorkArea.Width / 232));
            int pages = (matches.Count + capacity - 1) / capacity;
            page = Math.Max(0, Math.Min(pages - 1, page));
            var preview = new WindowPreviews(matches.Skip(page * capacity).Take(capacity).ToList(), page, pages,
                delegate(int next) { OpenPreviews(item, next); }) { Owner = this };
            preview.SelectWindow = delegate(OpenWindow window) { Native.Activate(window.Handle); };
            preview.MouseEnter += delegate { if (previewDismiss != null) previewDismiss.Stop(); };
            preview.MouseLeave += delegate { QueuePreviewDismiss(); };
            preview.Closed += delegate { if (windowPreviews == preview) { windowPreviews = null; previewOwner = null; } lastHover = DateTime.UtcNow; };
            windowPreviews = preview;
            preview.Show(); preview.UpdateLayout();
            var source = PresentationSource.FromVisual(this);
            Point anchor = item.Button.PointToScreen(new Point(item.Button.ActualWidth / 2, 0));
            if (source != null) anchor = source.CompositionTarget.TransformFromDevice.Transform(anchor);
            Rect work = SystemParameters.WorkArea;
            preview.Left = Math.Max(work.Left, Math.Min(work.Right - preview.ActualWidth, anchor.X - preview.ActualWidth / 2));
            preview.Top = Math.Max(work.Top, anchor.Y - preview.ActualHeight - 12);
        }
        void PopulateAppMenu(ContextMenu menu, AppVisual item)
        {
            menu.Items.Clear();
            var destinations = new MenuItem { Header = "Recentes, projetos e tarefas", IsEnabled = false };
            destinations.Items.Add(new MenuItem { Header = "Carregando…", IsEnabled = false }); menu.Items.Add(destinations);
            var matches = AppWindows(item);
            if (matches.Count > 0)
            {
                var group = new MenuItem { Header = "Janelas abertas" };
                foreach (var window in matches)
                {
                    OpenWindow captured = window; var entry = new MenuItem { Header = window.Title };
                    entry.Click += delegate { Native.Activate(captured.Handle); }; group.Items.Add(entry);
                }
                menu.Items.Add(group);
                AddMenu(menu, matches.Count > 1 ? "Fechar todas as janelas" : "Fechar janela", delegate
                { foreach (var window in AppWindows(item)) Native.RequestClose(window.Handle); });
            }
            AddMenu(menu, "Abrir nova janela", delegate { Bounce(item); Launch(item.App.Target); });
            menu.Items.Add(new Separator());
            if (item.Window == null)
            {
                AddMenu(menu, "Mover para a esquerda", delegate { MoveApp(item.App, -1); });
                AddMenu(menu, "Mover para a direita", delegate { MoveApp(item.App, 1); });
                AddMenu(menu, "Remover deste ambiente", delegate { Profile.Apps.Remove(item.App); Save(); Build(); RefreshSettings(); });
            }
            else AddMenu(menu, "Fixar neste ambiente", delegate
            { if (System.IO.File.Exists(item.App.Target)) { Profile.Apps.Add(item.App); Save(); Build(); RefreshSettings(); } });
            if (IsPreview) { destinations.Header = "Recentes indisponíveis na demonstração"; return; }
            IntPtr handle = matches.Count == 0 ? IntPtr.Zero : matches[0].Handle;
            // Shell COM requires an STA. Read outside the UI thread so a slow Shell handler cannot freeze the dock.
            var reader = new Thread(delegate()
            {
                List<AppDestination> entries;
                try { entries = AppDestinations.Read(item.App.Target, handle); }
                catch (Exception error) { Program.Log(error); entries = new List<AppDestination>(); }
                if (Dispatcher.HasShutdownStarted) return;
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (!menu.IsOpen || !menu.Items.Contains(destinations)) return;
                    destinations.Items.Clear(); destinations.IsEnabled = entries.Count > 0;
                    if (entries.Count == 0) { destinations.Header = "Aplicativo sem recentes ou tarefas publicados"; return; }
                    foreach (var destination in entries)
                    {
                        AppDestination captured = destination;
                        var entry = new MenuItem { Header = destination.Title, ToolTip = destination.Target + " " + destination.Arguments };
                        entry.Click += delegate
                        {
                            try { captured.Open(); }
                            catch (Exception e)
                            {
                                if (!(e is Win32Exception) && !(e is InvalidOperationException) && !(e is System.IO.IOException)) throw;
                                MessageBox.Show("Não foi possível abrir este item.\n" + e.Message, "Aurora Dock");
                            }
                        };
                        destinations.Items.Add(entry);
                    }
                }));
            });
            reader.IsBackground = true; reader.SetApartmentState(ApartmentState.STA); reader.Start();
        }
    }
}
