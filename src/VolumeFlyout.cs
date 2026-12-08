using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Threading;

namespace AuroraDock
{
    internal sealed class VolumeFlyout : IDisposable
    {
        readonly Button target;
        readonly Popup popup;
        readonly Border frame;
        readonly Slider slider;
        readonly TextBlock value;
        readonly Button mute;
        readonly Action closed;
        readonly DispatcherTimer refresh = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        readonly DispatcherTimer leave = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
        DateTime outsideSince = DateTime.MinValue;
        IVolumeController audio;
        readonly Func<IVolumeController> createAudio;
        bool updating, muted, disposed;
        public bool IsOpen { get { return popup.IsOpen; } }
        public bool IsInteracting
        {
            get
            {
                if (!popup.IsOpen || disposed) return false;
                // Layered windows can retain stale WPF hover/capture after focus changes.
                // Physical cursor position and the actual button state are authoritative.
                if (CaptureIsDragging(slider.IsMouseCaptureWithin, Native.LeftMousePressed)) return true;
                if (slider.IsMouseCaptureWithin) Mouse.Capture(null);
                Point pointer;
                if (!Native.TryCursor(out pointer) || frame.ActualWidth <= 0 || target.ActualWidth <= 0 || PresentationSource.FromVisual(frame) == null) return false;
                Rect anchor = new Rect(target.PointToScreen(new Point()), target.PointToScreen(new Point(target.ActualWidth, target.ActualHeight)));
                Rect flyout = new Rect(frame.PointToScreen(new Point()), frame.PointToScreen(new Point(frame.ActualWidth, frame.ActualHeight)));
                return KeepOpen(anchor, flyout, pointer, false);
            }
        }
        internal Slider Slider { get { return slider; } }
        internal Button MuteButton { get { return mute; } }
        internal FrameworkElement View { get { return frame; } }
        internal static bool CaptureIsDragging(bool captured, bool pressed) { return captured && pressed; }
        public VolumeFlyout(Button button, Action onClose, Func<IVolumeController> factory)
        {
            target = button; closed = onClose; createAudio = factory;
            value = new TextBlock { FontSize = 12, Height = 38, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 0, 0, 8) };
            slider = new Slider { Orientation = Orientation.Vertical, Minimum = 0, Maximum = 100, Width = 38, Height = 150, HorizontalAlignment = HorizontalAlignment.Center, SmallChange = 1, LargeChange = 5, ToolTip = null };
            AutomationProperties.SetName(slider, "Volume geral do Windows");
            mute = new Button { Content = "Silenciar", Margin = new Thickness(0, 8, 0, 0) };
            var panel = new StackPanel(); panel.Children.Add(value); panel.Children.Add(slider); panel.Children.Add(mute);
            frame = new Border { Width = 136, Child = panel, CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Padding = new Thickness(14) };
            UiTheme.Use(frame, Border.BackgroundProperty, "BrushSurfacePrimary"); UiTheme.Use(frame, Border.BorderBrushProperty, "BrushGlassRim");
            popup = new Popup { Child = frame, PlacementTarget = target, Placement = PlacementMode.Custom, AllowsTransparency = true, StaysOpen = true,
                CustomPopupPlacementCallback = delegate(Size size, Size anchor, Point offset) { return new[] { new CustomPopupPlacement(new Point((anchor.Width - size.Width) / 2, -size.Height + 8), PopupPrimaryAxis.Vertical) }; } };
            // Hover must not capture the mouse: a dismissing popup otherwise fights Thumb capture.
            popup.Opened += delegate { outsideSince = DateTime.MinValue; Refresh(); refresh.Start(); leave.Start(); };
            popup.Closed += delegate { refresh.Stop(); leave.Stop(); ReleaseAudio(); closed(); };
            frame.MouseEnter += delegate { outsideSince = DateTime.MinValue; };
            frame.MouseLeave += delegate { QueueClose(); };
            frame.PreviewKeyDown += delegate(object sender, KeyEventArgs e) { if (e.Key == Key.Escape) { Close(); e.Handled = true; } };
            refresh.Tick += delegate { Refresh(); };
            leave.Tick += delegate { CheckHover(); };
            slider.ValueChanged += delegate
            {
                if (updating || audio == null) return;
                TryAudio(delegate { audio.SetVolume(slider.Value); UpdateLabel(slider.Value); });
            };
            mute.Click += delegate { if (audio != null) TryAudio(delegate { audio.SetMuted(!muted); Refresh(); }); };
        }
        public void Open() { if (disposed) return; outsideSince = DateTime.MinValue; if (!popup.IsOpen) popup.IsOpen = true; }
        public void QueueClose() { if (popup.IsOpen && outsideSince == DateTime.MinValue) outsideSince = DateTime.UtcNow; }
        public void Close() { popup.IsOpen = false; }
        internal static bool KeepOpen(Rect anchor, Rect flyout, Point pointer, bool dragging)
        {
            if (dragging) return true;
            // This corridor covers the icon, popup and the path between their separate HWNDs.
            anchor.Union(flyout); anchor.Inflate(12, 10); return anchor.Contains(pointer);
        }
        void CheckHover()
        {
            if (!popup.IsOpen || disposed) return;
            if (IsInteracting) { outsideSince = DateTime.MinValue; return; }
            if (outsideSince == DateTime.MinValue) outsideSince = DateTime.UtcNow;
            if ((DateTime.UtcNow - outsideSince).TotalMilliseconds >= 300) Close();
        }
        void UpdateLabel(double level) { value.Text = "Volume geral\n" + Math.Round(level) + "%" + (muted ? " · mudo" : ""); }
        internal void Refresh()
        {
            if (disposed || CaptureIsDragging(slider.IsMouseCaptureWithin, Native.LeftMousePressed)) return;
            TryAudio(delegate
            {
                if (audio == null) audio = createAudio();
                double level; audio.Read(out level, out muted);
                updating = true;
                try { slider.Value = level; slider.IsEnabled = mute.IsEnabled = true; UpdateLabel(level); mute.Content = muted ? "Ativar som" : "Silenciar"; }
                finally { updating = false; }
            });
        }
        void TryAudio(Action operation)
        {
            try { operation(); }
            catch (COMException) { Unavailable(); }
            catch (InvalidCastException) { Unavailable(); }
        }
        void Unavailable() { ReleaseAudio(); slider.IsEnabled = mute.IsEnabled = false; value.Text = "Saída de áudio\nindisponível"; }
        void ReleaseAudio() { if (audio != null) { audio.Dispose(); audio = null; } }
        public void Dispose() { if (disposed) return; disposed = true; Close(); refresh.Stop(); leave.Stop(); ReleaseAudio(); }
    }
}
