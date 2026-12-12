using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace AuroraDock
{
    // DWM owns the live images; the dock never captures application contents to disk.
    internal sealed class WindowPreviews : Window
    {
        [StructLayout(LayoutKind.Sequential)] struct Rectangle { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] struct Thumbnail
        {
            public uint Flags; public Rectangle Destination, Source; public byte Opacity;
            [MarshalAs(UnmanagedType.Bool)] public bool Visible;
            [MarshalAs(UnmanagedType.Bool)] public bool ClientOnly;
        }
        [StructLayout(LayoutKind.Sequential)] struct NativeSize { public int Width, Height; }
        [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(IntPtr destination, IntPtr source, out IntPtr thumbnail);
        [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(IntPtr thumbnail);
        [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(IntPtr thumbnail, ref Thumbnail properties);
        [DllImport("dwmapi.dll")] static extern int DwmQueryThumbnailSourceSize(IntPtr thumbnail, out NativeSize size);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool PostMessage(IntPtr hwnd, uint message, IntPtr wparam, IntPtr lparam);
        readonly List<IntPtr> thumbnails = new List<IntPtr>();
        readonly List<FrameworkElement> slots = new List<FrameworkElement>();
        readonly List<OpenWindow> windows;
        internal Action<OpenWindow> SelectWindow;
        internal WindowPreviews(List<OpenWindow> items, int page, int pages, Action<int> changePage)
        {
            windows = items; Title = "Janelas abertas"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false; ShowActivated = false; Topmost = true; SizeToContent = SizeToContent.WidthAndHeight;
            Background = UiTheme.Get("BrushSurfacePrimary");
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8) };
            foreach (var item in items)
            {
                var column = new StackPanel { Width = 216, Margin = new Thickness(4) };
                var heading = new DockPanel();
                var close = new Button { Content = "✕", Width = 32, Height = 30, FontSize = 16,
                    Foreground = Brushes.White, Background = new SolidColorBrush(Color.FromRgb(190, 45, 55)),
                    ToolTip = "Fechar janela" };
                DockPanel.SetDock(close, Dock.Right); heading.Children.Add(close);
                heading.Children.Add(new TextBlock { Text = item.Title, TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center, Foreground = UiTheme.Get("BrushDockTextPrimary"), ToolTip = item.Title });
                column.Children.Add(heading);
                var slot = new Grid { Height = 126, Background = UiTheme.Get("BrushWidgetBase"), Margin = new Thickness(0, 5, 0, 0) };
                slot.Children.Add(new TextBlock { Text = "Prévia indisponível", HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center, Foreground = UiTheme.Get("BrushDockTextSecondary") });
                var select = new Button { Content = slot, Padding = new Thickness(0), BorderThickness = new Thickness(0),
                    HorizontalContentAlignment = HorizontalAlignment.Stretch, ToolTip = "Selecionar " + item.Title };
                OpenWindow captured = item;
                select.Click += delegate { if (SelectWindow != null) SelectWindow(captured); Close(); };
                close.Click += delegate
                {
                    // WM_CLOSE lets the application show its normal unsaved-document prompt.
                    Native.RequestClose(captured.Handle);
                };
                column.Children.Add(select); row.Children.Add(column); slots.Add(slot);
            }
            var content = new StackPanel(); content.Children.Add(row);
            var dismiss = new Button { Content = "✕", Width = 32, Height = 28,
                HorizontalAlignment = HorizontalAlignment.Right, ToolTip = "Fechar painel de prévias" };
            dismiss.Click += delegate { Close(); }; content.Children.Add(dismiss);
            var refresh = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            refresh.Tick += delegate
            {
                bool changed = false;
                for (int i = windows.Count - 1; i >= 0; i--)
                {
                    if (Native.WindowExists(windows[i].Handle)) continue;
                    windows.RemoveAt(i); slots.RemoveAt(i); row.Children.RemoveAt(i); changed = true;
                }
                if (!changed) return;
                if (windows.Count == 0) { Close(); return; }
                foreach (var thumbnail in thumbnails) if (thumbnail != IntPtr.Zero) DwmUnregisterThumbnail(thumbnail);
                thumbnails.Clear(); UpdateLayout(); RegisterImages();
            };
            Loaded += delegate { refresh.Start(); };
            Closed += delegate { refresh.Stop(); };
            if (pages > 1)
            {
                var navigation = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
                var previous = new Button { Content = "Anterior", IsEnabled = page > 0, Margin = new Thickness(4) };
                var next = new Button { Content = "Próxima", IsEnabled = page + 1 < pages, Margin = new Thickness(4) };
                previous.Click += delegate { changePage(page - 1); }; next.Click += delegate { changePage(page + 1); };
                navigation.Children.Add(previous); navigation.Children.Add(new TextBlock { Text = (page + 1) + " / " + pages,
                    Foreground = UiTheme.Get("BrushDockTextPrimary"), VerticalAlignment = VerticalAlignment.Center }); navigation.Children.Add(next);
                content.Children.Add(navigation);
            }
            Content = new Border { Child = content, BorderThickness = new Thickness(1), BorderBrush = UiTheme.Get("BrushBorderSubtle") };
            SourceInitialized += delegate { Native.SetToolWindow(this); };
            ContentRendered += delegate { RegisterImages(); };
            Closed += delegate { foreach (var thumbnail in thumbnails) if (thumbnail != IntPtr.Zero) DwmUnregisterThumbnail(thumbnail); thumbnails.Clear(); };
            PreviewKeyDown += delegate(object sender, System.Windows.Input.KeyEventArgs e)
            { if (e.Key == System.Windows.Input.Key.Escape) { Close(); e.Handled = true; } };
        }
        void RegisterImages()
        {
            var source = (HwndSource)PresentationSource.FromVisual(this);
            // ContentRendered can already be queued when a quick click closes the panel.
            if (!IsVisible || source == null || source.CompositionTarget == null || thumbnails.Count > 0) return;
            for (int i = 0; i < slots.Count; i++)
            {
                IntPtr thumbnail;
                if (DwmRegisterThumbnail(source.Handle, windows[i].Handle, out thumbnail) < 0) continue;
                thumbnails.Add(thumbnail);
                NativeSize size; if (DwmQueryThumbnailSourceSize(thumbnail, out size) < 0 || size.Width <= 0 || size.Height <= 0) continue;
                var slot = slots[i]; Point origin = slot.TranslatePoint(new Point(), this);
                double scale = Math.Min(slot.ActualWidth / size.Width, slot.ActualHeight / size.Height);
                double width = size.Width * scale, height = size.Height * scale;
                Point top = source.CompositionTarget.TransformToDevice.Transform(new Point(origin.X + (slot.ActualWidth - width) / 2, origin.Y + (slot.ActualHeight - height) / 2));
                Point bottom = source.CompositionTarget.TransformToDevice.Transform(new Point(origin.X + (slot.ActualWidth + width) / 2, origin.Y + (slot.ActualHeight + height) / 2));
                var properties = new Thumbnail { Flags = 1 | 4 | 8 | 16, Visible = true, Opacity = 255,
                    Destination = new Rectangle { Left = (int)top.X, Top = (int)top.Y, Right = (int)bottom.X, Bottom = (int)bottom.Y } };
                if (DwmUpdateThumbnailProperties(thumbnail, ref properties) >= 0) ((Grid)slot).Children.Clear();
            }
        }
    }
}
