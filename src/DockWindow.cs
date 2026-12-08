using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Controls.Primitives;

using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace AuroraDock
{
    /// <summary>Coordena interface, animação e serviços da doca na thread do Dispatcher.</summary>
    public class DockWindow : Window
    {
        public readonly DockConfig Config;
        public readonly ConfigStore Store;
        public readonly bool IsPreview;
        public FocusTimer Pomodoro;
        public SettingsWindow Settings;
        Grid root;
        Border surface, hint;
        System.Windows.Shapes.Line focusProgress, focusTrack;
        StackPanel bar, apps, widgets;
        TextBlock clockTime, clockDate, focusTime, focusState, batteryText, profileText;
        ScrollViewer appScroll;
        readonly DispatcherTimer pulse = new DispatcherTimer();
        readonly DispatcherTimer dismiss = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        readonly TranslateTransform revealTranslate = new TranslateTransform();
        Grid capsuleLayer;
        DesktopEvents desktopEvents;
        EdgeMouseTrigger edgeTrigger;
        bool visibilityQueued, applicationActive, fullscreenActive;
        Rect lastRegion = Rect.Empty;
        double regionRadiusX, regionRadiusY;
        readonly List<AppVisual> visuals = new List<AppVisual>();
        List<OpenWindow> windows = new List<OpenWindow>();
        Forms.NotifyIcon tray;
        DateTime lastHover = DateTime.UtcNow;
        DateTime keyboardRevealUntil = DateTime.MinValue;
        DateTime? dismissAt;
        DateTime sampledTime = DateTime.Now;
        bool hidden, closing;
        int openMenus;
        readonly HashSet<ContextMenu> activeMenus = new HashSet<ContextMenu>();
        TaskbarReplacement replacement;
        bool nativeShowing;
        string signature = "";
        readonly SpringEngine motion;
        readonly SpringValue slide = new SpringValue(0);
        readonly WidgetSampler sampler = new WidgetSampler();
        readonly TranslateTransform dockSlide = new TranslateTransform();
        AltDoubleTap altGesture;
        VolumeFlyout volumeFlyout;
        bool OverlayOpen { get { return openMenus > 0 || (volumeFlyout != null && volumeFlyout.IsOpen); } }
        Popup floatingTip;
        Border tipCapsule;
        TextBlock tipText;
        readonly SpringValue tipFade = new SpringValue(0), tipX = new SpringValue(0);
        readonly TranslateTransform tipTranslate = new TranslateTransform();
        AppVisual tooltipOwner;
        string sampledBattery = "";
        int sampleGeneration;
        bool dockActive = true, resumeFocus;
        public bool DockActive { get { return dockActive; } }
        internal bool AnimationRunning { get { return motion.Running; } }
        internal bool PollingActive { get { return pulse.IsEnabled; } }

        public bool HotKeyAvailable { get; private set; }
        internal bool SuppressDialogs { get; set; }
        internal bool ReplacementActive { get { return replacement != null && replacement.Enabled; } }
        public double ExpandedHeight { get { return Config.IconSize + 78; } }
        internal double CapsuleHeight { get { return Config.IconSize + 28; } }
        internal double MaximumIconScale { get { return Math.Min(1.18, (CapsuleHeight - 14) / (Config.IconSize + 8)); } }
        int ReservedPixels
        {
            get
            {
                var source = PresentationSource.FromVisual(this);
                double scale = source == null ? 1 : source.CompositionTarget.TransformToDevice.M22;
                return Config.AutoHide ? 0 : (int)Math.Ceiling((CapsuleHeight + 12) * scale);
            }
        }
        DockProfile Profile { get { return Config.Profiles[Config.ActiveProfile]; } }
        Brush TextColor { get { return UiTheme.Get("BrushDockTextPrimary"); } }
        Brush MutedColor { get { return UiTheme.Get("BrushDockTextSecondary"); } }

        class AppVisual
        {
            public DockApp App; public OpenWindow Window;
            public Button Button; public FrameworkElement Icon; public Border Dot;
            public ScaleTransform Scale; public TranslateTransform Translate;
            public readonly SpringValue Zoom = new SpringValue(1), Press = new SpringValue(1), X = new SpringValue(0), Y = new SpringValue(0);
            public double Center;
        }

        public DockWindow(DockConfig config, ConfigStore store, bool preview)
        {
            motion = new SpringEngine(RenderMotion); UiTheme.SetGlassOpacity(config.Opacity); UiTheme.SetGlassColor(config.DockColor); UiTheme.Apply(config.LightTheme);
            Config = config; Store = store; IsPreview = preview; sampledBattery = preview ? "Na tomada" : "…"; Pomodoro = new FocusTimer(config.FocusMinutes);
            Title = "Aurora Dock"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true; Background = Brush("#00000000"); ShowInTaskbar = false;
            ShowActivated = false; Topmost = true; SizeToContent = SizeToContent.Width; Height = ExpandedHeight;
            FontFamily = new FontFamily("Segoe UI"); UseLayoutRounding = true;
            AllowDrop = true;
            ToolTipService.SetInitialShowDelay(this, 350);
            SourceInitialized += delegate
            {
                Native.SetToolWindow(this);
                Native.DisableNonClientEffects(new WindowInteropHelper(this).Handle);
                if (!IsPreview)
                {
                    HotKeyAvailable = Native.HotKey(this);
                    altGesture = new AltDoubleTap(delegate { if (!closing) Dispatcher.BeginInvoke(new Action(ToggleReveal)); });
                    desktopEvents = new DesktopEvents(QueueVisibility);
                    HwndSource.FromHwnd(new WindowInteropHelper(this).Handle).AddHook(WindowHook);
                }
            };
            Loaded += delegate
            {
                Position();
                if (!IsPreview) { if (tray == null) CreateTray(); if (replacement == null) replacement = new TaskbarReplacement(Store.DirectoryPath); if (DockActive) { SyncShell(); pulse.Start(); StartSampling(); RefreshVisibility(); } }
            };
            SizeChanged += delegate { Position(); UpdateWindowRegion(); UpdateEdgeTrigger(); };
            LocationChanged += delegate { UpdateEdgeTrigger(); };
            LayoutUpdated += delegate { if (!IsPreview && DockActive) { UpdateWindowRegion(); UpdateEdgeTrigger(); } };
            Deactivated += delegate { CloseMenus(); if (volumeFlyout != null && !volumeFlyout.IsInteracting) volumeFlyout.Close(); ResetMagnify(); QueueVisibility(); };
            StateChanged += delegate { if (DockActive && WindowState == WindowState.Minimized) { WindowState = WindowState.Normal; Native.KeepTopmost(this); } };
            MouseEnter += delegate { keyboardRevealUntil = DateTime.MinValue; Reveal(); QueueVisibility(); lastHover = DateTime.UtcNow; };
            MouseMove += delegate(object sender, MouseEventArgs e) { lastHover = DateTime.UtcNow; Magnify(e.GetPosition(apps)); };
            MouseLeave += delegate { ResetMagnify(); ScheduleDismiss(); };
            PreviewMouseWheel += delegate(object sender, MouseWheelEventArgs e)
            {
                if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) appScroll.ScrollToHorizontalOffset(appScroll.HorizontalOffset - e.Delta);
                else SwitchProfile(e.Delta < 0 ? 1 : -1);
                e.Handled = true;
            };
            DragOver += delegate(object sender, DragEventArgs e)
            { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; Reveal(); };
            Drop += delegate(object sender, DragEventArgs e)
            {
                if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
                AddPaths((string[])e.Data.GetData(DataFormats.FileDrop)); e.Handled = true;
            };
            Closing += delegate
            {
                closing = true; CloseMenus(); dismiss.Stop(); StopRevealAnimation(); StopEdgeTrigger(); pulse.Stop(); sampler.Dispose(); sampleGeneration++; motion.Dispose(); CloseTip();
                RestoreShell();

                if (altGesture != null) altGesture.Dispose();
                if (volumeFlyout != null) volumeFlyout.Dispose();
                if (desktopEvents != null) desktopEvents.Dispose();
                Native.UnregisterHotKey(new WindowInteropHelper(this).Handle, 1);
                if (Settings != null) Settings.Close();
                if (tray != null) { tray.Visible = false; tray.Dispose(); }
            };
            pulse.Interval = TimeSpan.FromMilliseconds(250);
            pulse.Tick += delegate { Tick(); };
            dismiss.Tick += delegate { dismiss.Stop(); if (!IsPreview) RefreshVisibility(true); };
            Build();
        }

        internal DockWindow(DockConfig config, ConfigStore store, bool preview, TaskbarReplacement shell) : this(config, store, preview) { replacement = shell; }

        IntPtr WindowHook(IntPtr hwnd, int message, IntPtr wparam, IntPtr lparam, ref bool handled)
        {
            // WS_EX_NOACTIVATE keeps ordinary dock clicks from stealing app focus.
            // Menus explicitly activate the owner; close them when another app takes over.
            if (message == 0x001C && wparam == IntPtr.Zero) CloseMenus();
            if (message == 0x0312 && wparam.ToInt32() == 1) { SetDockActive(!DockActive); handled = true; }
            if (message == 0x007E || message == 0x02E0) Dispatcher.BeginInvoke(new Action(RestartDock));
            if (message == 0x0084)
            {
                if (root == null || Content != root) { handled = true; return new IntPtr(-1); }
                long packed = lparam.ToInt64();
                Point point = PointFromScreen(new Point((short)(packed & 0xffff), (short)((packed >> 16) & 0xffff)));
                FrameworkElement hitSurface = hidden ? hint : surface;
                bool hit = !nativeShowing && hitSurface.TransformToAncestor(this).TransformBounds(new Rect(hitSurface.RenderSize)).Contains(point);
                if (!hit && !nativeShowing)
                    hit = visuals.Any(v => v.Icon.IsDescendantOf(this) && v.Icon.TransformToAncestor(this).TransformBounds(new Rect(v.Icon.RenderSize)).Contains(point));
                if (!hit) { handled = true; return new IntPtr(-1); }
            }
            return IntPtr.Zero;
        }

        public static Brush Brush(string color) { return (Brush)new BrushConverter().ConvertFromString(color); }
        /// <summary>Reconstrói os controles a partir do perfil ativo e das preferências atuais.</summary>
        public void Build()
        {
            dismissAt = null;
            if (volumeFlyout != null) { volumeFlyout.Dispose(); volumeFlyout = null; }
            motion.Stop(); dismiss.Stop(); StopRevealAnimation(); StopEdgeTrigger(); CloseMenus(); CloseTip(); Config.Normalize(); UiTheme.SetGlassOpacity(Config.Opacity); UiTheme.SetGlassColor(Config.DockColor); UiTheme.Apply(Config.LightTheme); visuals.Clear(); signature = ""; hidden = false; Height = ExpandedHeight; lastRegion = Rect.Empty;
            clockTime = clockDate = focusTime = focusState = batteryText = null;
            root = new Grid { Margin = new Thickness(12, 0, 12, 10), ClipToBounds = false, RenderTransform = dockSlide };
            var outer = capsuleLayer = new Grid { Height = CapsuleHeight, VerticalAlignment = VerticalAlignment.Bottom, RenderTransform = revealTranslate };
            outer.SizeChanged += delegate { outer.Clip = new RectangleGeometry(new Rect(outer.RenderSize), 20, 20); UpdateWindowRegion(); };
            surface = new Border
            {
                Height = CapsuleHeight, VerticalAlignment = VerticalAlignment.Bottom,
                CornerRadius = new CornerRadius(20), BorderThickness = new Thickness(1),
                BorderBrush = UiTheme.Get("BrushBorderSubtle"),
                Background = UiTheme.Get("BrushGlassFallback")
            };
            UiTheme.Use(surface, Border.BorderBrushProperty, "BrushGlassRim");
            UiTheme.Use(surface, Border.BackgroundProperty, "BrushGlassFallback");
            focusProgress = new System.Windows.Shapes.Line { StrokeThickness = 2, Stroke = Brush(Profile.Accent), StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(14, 0, 14, 3), RenderTransformOrigin = new Point(0, .5), RenderTransform = new ScaleTransform(0, 1) };
            var track = focusTrack = new System.Windows.Shapes.Line { Stroke = UiTheme.Get("BrushWidgetTrack"), StrokeThickness = 2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(14, 0, 14, 3) };
            track.Margin = focusProgress.Margin = new Thickness(0);
            Canvas.SetLeft(track, 14); Canvas.SetBottom(track, 3); Canvas.SetLeft(focusProgress, 14); Canvas.SetBottom(focusProgress, 3);
            var progressLayer = new Canvas { IsHitTestVisible = false }; progressLayer.Children.Add(track); progressLayer.Children.Add(focusProgress); surface.Child = progressLayer;
            surface.SizeChanged += delegate { track.X2 = focusProgress.X2 = Math.Max(0, surface.ActualWidth - 30); UpdateWindowRegion();  };
            bar = new StackPanel { Height = CapsuleHeight, Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(9, 0, 9, 0) };
            bar.SizeChanged += delegate { bar.Clip = new RectangleGeometry(new Rect(bar.RenderSize), 18, 18); };
            Button start = PlainButton("", "Iniciar", 38);
            var startMark = new System.Windows.Controls.Primitives.UniformGrid { Rows = 2, Columns = 2, Width = 17, Height = 17 };
            for (int square = 0; square < 4; square++) startMark.Children.Add(new Border { Background = TextColor, Margin = new Thickness(1), CornerRadius = new CornerRadius(1) });
            start.Content = startMark; start.Click += delegate { SystemAction(ShellAction.Start); }; bar.Children.Add(start);
            Button search = PlainButton("\uE721", "Buscar aplicativos e arquivos", 34);
            search.Click += delegate { SystemAction(ShellAction.Search); }; bar.Children.Add(search);
            Separator(bar);
            apps = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(Config.IconSize * .5, 0, Config.IconSize * .5, 0) };
            foreach (DockApp app in Profile.Apps) AddAppVisual(app, null);
            appScroll = new ScrollViewer { Content = apps, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalAlignment = VerticalAlignment.Bottom, CanContentScroll = false, MaxWidth = 670 };
            bar.Children.Add(appScroll);
            widgets = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom, Height = CapsuleHeight };
            Separator(widgets);
            var profileButton = PlainButton("", "Ambiente: " + Profile.Name + " · role para trocar", Config.MinimalMode ? 22 : 87);
            if (Config.MinimalMode) profileButton.Content = new Border { Width = 6, Height = 6, Background = Brush(Profile.Accent), CornerRadius = new CornerRadius(3) };
            else { profileText = Label(Profile.Name, 11, false); profileButton.Content = profileText; }
            profileButton.Click += delegate { ProfileMenu(profileButton); }; widgets.Children.Add(profileButton);
            if (Config.ShowClock)
            {
                clockTime = Label("", 12, true); clockDate = Label("", 9, false);
                if (Config.MinimalMode) clockDate.Visibility = Visibility.Collapsed;
                Button clock = Widget(clockTime, clockDate, Config.MinimalMode ? 49 : 83);
                ToolTipService.SetIsEnabled(clock, false);
                clock.Click += delegate { SystemAction(ShellAction.Notifications); }; widgets.Children.Add(clock);
            }
            if (Config.ShowPomodoro && !Config.MinimalMode)
            {
                focusTime = Label("", 16, true); focusState = Label("", 10, false);
                Button focus = Widget(focusTime, focusState, 92); focus.ToolTip = "Clique: iniciar/pausar · botão direito: reiniciar";
                focus.Click += delegate { Pomodoro.Toggle(DateTime.UtcNow); UpdateWidgets(); };
                var menu = TrackedMenu(); var reset = new MenuItem { Header = "Reiniciar Pomodoro" };
                reset.Click += delegate { Pomodoro.Reset(Config.FocusMinutes); UpdateWidgets(); }; menu.Items.Add(reset); focus.ContextMenu = menu;
                widgets.Children.Add(focus);
            }
            if (Config.ShowBattery && !Config.MinimalMode)
            {
                batteryText = Label("", 13, true);
                Button battery = Widget(batteryText, Label("energia", 10, false), 88); battery.ToolTip = "Configurações de energia";
                battery.Click += delegate { Launch("ms-settings:powersleep"); }; widgets.Children.Add(battery);
            }
            bar.Children.Add(widgets);
            Button quick = PlainButton("\uE767", "Som, rede e configurações rápidas", 32); quick.Click += delegate { SystemAction(ShellAction.QuickSettings); }; bar.Children.Add(quick);
            ToolTipService.SetIsEnabled(quick, false);
            quick.MouseEnter += delegate
            {
                if (IsPreview) return;
                CloseTip();
                if (volumeFlyout == null) volumeFlyout = new VolumeFlyout(quick, delegate { ScheduleDismiss(); }, delegate { return new SystemVolume(); });
                dismiss.Stop(); volumeFlyout.Open();
            };
            quick.MouseLeave += delegate { if (volumeFlyout != null) volumeFlyout.QueueClose(); };
            Button more = PlainButton("\uE712", "Widgets, bandeja e personalização", 32); more.Click += delegate { MoreMenu(more); }; bar.Children.Add(more);
            Button desktop = PlainButton("\uE740", "Mostrar Área de Trabalho", 28);
            desktop.Focusable = false; desktop.Click += delegate { ShowDesktop(); }; bar.Children.Add(desktop);
            outer.Children.Add(surface); outer.Children.Add(bar);
            hint = new Border { Height = 5, Width = 132, CornerRadius = new CornerRadius(2.5), Background = Brush("#D9FFFFFF"), BorderBrush = Brush("#55000000"), BorderThickness = new Thickness(.5), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Visibility = Visibility.Collapsed };
            hint.MouseEnter += delegate { dismiss.Stop(); Reveal(); };
            root.Children.Add(outer); root.Children.Add(hint); Content = root;
            var context = TrackedMenu();
            AddMenu(context, "Personalizar…", OpenSettings); AddMenu(context, "Próximo ambiente", delegate { SwitchProfile(1); });
            AddMenu(context, "Adicionar aplicativo…", PickApps); context.Items.Add(new Separator());
            AddMenu(context, "Bandeja original do Windows · 15 s", ShowNativeTray);
            AddMenu(context, "Restaurar barra original", RestoreOriginal); context.Items.Add(new Separator());
            AddMenu(context, "Sair do Aurora Dock", Close); surface.ContextMenu = context;
            outer.ContextMenu = context;
            dockSlide.Y = slide.Value; UiTheme.BindTree(root); UpdateWidgets(); Position();
            if (!IsPreview && DockActive) { RefreshWindows(windows);  }
            if (!IsPreview && IsLoaded && DockActive) SyncShell();
            if (!IsPreview && IsLoaded && DockActive) QueueVisibility();
            if (!DockActive) { slide.Snap(ExpandedHeight + 16); dockSlide.Y = slide.Value; Hide(); }
            else if (!IsPreview && Math.Abs(slide.Value - slide.Target) > .001) motion.Wake();
        }

        TextBlock Label(string text, double size, bool strong)
        {
            var label = new TextBlock { Text = text, FontSize = size, FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal, HorizontalAlignment = HorizontalAlignment.Center };
            Typography.SetNumeralAlignment(label, FontNumeralAlignment.Tabular);
            UiTheme.Use(label, TextBlock.ForegroundProperty, strong ? "BrushDockTextPrimary" : "BrushDockTextSecondary"); return label;
        }
        Button Widget(TextBlock main, TextBlock sub, double width)
        {
            var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; panel.Children.Add(main); panel.Children.Add(sub);
            string color = main == focusTime ? "ColorWidgetFocus" : main == batteryText ? "ColorWidgetBattery" : "ColorWidgetClock";
            UiTheme.Use(main, TextBlock.ForegroundProperty, "BrushWidgetText"); UiTheme.Use(sub, TextBlock.ForegroundProperty, "BrushWidgetText");
            var background = new Grid();
            var smoke = new Border { CornerRadius = new CornerRadius(12), Background = UiTheme.Get("BrushWidgetBase") };
            var tint = new Border { CornerRadius = new CornerRadius(12) };
            var c = (Color)FindResource(color);
            if (Config.VividWidgets) tint.Background = new LinearGradientBrush(c, Color.FromRgb((byte)(c.R * .65), (byte)(c.G * .65), (byte)(c.B * .65)), 65);
            else { tint.Opacity = .22; tint.Background = new RadialGradientBrush(c, Colors.Transparent) { GradientOrigin = new Point(0, 0), Center = new Point(0, 0), RadiusX = 1, RadiusY = 1 }; }
            background.Children.Add(smoke); background.Children.Add(tint); if (main != clockTime) background.Children.Add(panel);
            // The clock needs only typography and restrained chrome; other widget materials stay intact.
            var widget = new Button { Style = (Style)FindResource("DockButton"), Content = main == clockTime ? (object)panel : background, Width = width, Height = CapsuleHeight, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(3, 0, 3, 0), Padding = new Thickness(2), Background = UiTheme.Get("BrushTransparent"), CacheMode = new BitmapCache() };
            if (main == clockTime) { UiTheme.Use(main, TextBlock.ForegroundProperty, "BrushDockTextPrimary"); UiTheme.Use(sub, TextBlock.ForegroundProperty, "BrushDockTextSecondary"); }
            else { widget.HorizontalContentAlignment = HorizontalAlignment.Stretch; widget.VerticalContentAlignment = VerticalAlignment.Stretch; }
            return widget;
        }

        Button PlainButton(string glyph, string tooltip, double width)
        {
            return new Button { Style = (Style)FindResource("DockButton"), Content = new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 16, Foreground = TextColor }, Width = width, Height = CapsuleHeight, Padding = new Thickness(0), Background = UiTheme.Get("BrushTransparent"), ToolTip = tooltip, VerticalAlignment = VerticalAlignment.Bottom };
        }
        void Separator(Panel panel)
        { var divider = new Border { Width = 1, Height = (Config.IconSize + 22) * .55, Margin = new Thickness(7, 0, 7, 0), VerticalAlignment = VerticalAlignment.Bottom, RenderTransform = new TranslateTransform(0, -(Config.IconSize + 22) * .225) }; UiTheme.Use(divider, Border.BackgroundProperty, "BrushDivider"); panel.Children.Add(divider); }

        static void AddMenu(ContextMenu menu, string title, Action action)
        { var item = new MenuItem { Header = title }; item.Click += delegate { action(); }; menu.Items.Add(item); }
        ContextMenu TrackedMenu()
        {
            var menu = new ContextMenu { StaysOpen = false };
            menu.Opened += delegate
            {
                CloseTip(); ResetMagnify(); activeMenus.Add(menu); openMenus = activeMenus.Count;
                if (volumeFlyout != null) volumeFlyout.Close();
                if (!IsPreview) { Native.SetForegroundWindow(new WindowInteropHelper(this).Handle); Activate(); Native.SetToolWindow(this); }
                menu.Focus(); Keyboard.Focus(menu);
                if (!IsPreview)
                {
                    var popupSource = PresentationSource.FromVisual(menu) as HwndSource;
                    if (popupSource != null) { Native.HideFromTaskbar(popupSource.Handle); Native.KeepTopmost(popupSource.Handle); }
                }
            };
            menu.PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            { if (e.Key == Key.Escape) { menu.IsOpen = false; e.Handled = true; } };
            menu.Closed += delegate { activeMenus.Remove(menu); openMenus = activeMenus.Count; lastHover = DateTime.UtcNow; };
            return menu;
        }
        void CloseMenus() { foreach (var menu in activeMenus.ToArray()) menu.IsOpen = false; }

        void AddAppVisual(DockApp app, OpenWindow open)
        {
            double size = Config.IconSize;
            var scale = new ScaleTransform(1, 1);
            FrameworkElement icon;
            ImageSource native = Native.IconFor(app.Target);
            if (native != null) icon = new Image { Source = native, Width = size, Height = size, Stretch = Stretch.Uniform };
            else icon = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size * .26), Background = Brush(app.Color), Child = new TextBlock { Text = app.Glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = size * .56, Foreground = UiTheme.Get("BrushIconInk"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            var translation = new TranslateTransform(); var transforms = new TransformGroup(); transforms.Children.Add(scale); transforms.Children.Add(translation);
            icon.CacheMode = new BitmapCache(1.5); RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
            var frame = new Border { Style = (Style)FindResource("DockIconFrame"), Child = icon, Width = size + 8, Height = size + 8, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 10), RenderTransform = transforms, RenderTransformOrigin = new Point(.5, 1) };
            var body = new Grid { Height = CapsuleHeight };
            body.Children.Add(frame);
            var dot = new Border { Width = 4, Height = 4, CornerRadius = new CornerRadius(2), Background = Brush(Profile.Accent), VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 4), Opacity = open != null ? 1 : 0 };
            body.Children.Add(dot);
            var button = new Button { Style = (Style)FindResource("DockIconButton"), Content = body, Width = size + 24, Height = CapsuleHeight, VerticalAlignment = VerticalAlignment.Bottom };
            var visual = new AppVisual { App = app, Window = open, Button = button, Icon = frame, Dot = dot, Scale = scale, Translate = translation };
            button.MouseEnter += delegate { ShowTip(visual); };
            button.MouseLeave += delegate { visual.Press.Target = 1; HideTip(visual); motion.Wake(); };
            button.PreviewMouseLeftButtonDown += delegate { visual.Press.Target = .90; motion.Wake(); };
            button.PreviewMouseLeftButtonUp += delegate { visual.Press.Target = 1; motion.Wake(); };
            button.LostMouseCapture += delegate { visual.Press.Target = 1; motion.Wake(); };
            button.Click += delegate { visual.Press.Target = 1; AppClick(visual); motion.Wake(); };
            button.PreviewMouseDown += delegate(object sender, MouseButtonEventArgs e)
            { if (e.ChangedButton == MouseButton.Middle) { Bounce(visual); Launch(app.Target); e.Handled = true; } };
            var menu = TrackedMenu(); AddMenu(menu, "Abrir nova janela", delegate { Bounce(visual); Launch(app.Target); });
            if (open == null)
            {
                AddMenu(menu, "Mover para a esquerda", delegate { MoveApp(app, -1); });
                AddMenu(menu, "Mover para a direita", delegate { MoveApp(app, 1); });
                AddMenu(menu, "Remover deste ambiente", delegate { Profile.Apps.Remove(app); Save(); Build(); RefreshSettings(); });
            }
            else AddMenu(menu, "Fixar neste ambiente", delegate
            { if (File.Exists(app.Target)) { Profile.Apps.Add(app); Save(); Build(); RefreshSettings(); } });
            button.ContextMenu = menu; visuals.Add(visual); apps.Children.Add(button);
        }

        void AppClick(AppVisual item)
        {
            if (item.Window != null) { Native.ToggleWindow(item.Window.Handle); return; }
            var matches = windows.Where(w => Match(item.App, w)).ToList();
            if (matches.Count == 1) Native.ToggleWindow(matches[0].Handle);
            else if (matches.Count > 1)
            {
                var menu = TrackedMenu();
                foreach (OpenWindow w in matches)
                { OpenWindow captured = w; AddMenu(menu, w.Title, delegate { Native.Activate(captured.Handle); }); }
                menu.PlacementTarget = item.Button; menu.IsOpen = true;
            }
            else { Bounce(item); Launch(item.App.Target); }
        }
        static bool Match(DockApp app, OpenWindow window)
        { return !String.IsNullOrEmpty(window.Path) && String.Equals(app.Target, window.Path, StringComparison.OrdinalIgnoreCase); }

        public void MoveApp(DockApp app, int direction)
        {
            int old = Profile.Apps.IndexOf(app), next = old + direction;
            if (old < 0 || next < 0 || next >= Profile.Apps.Count) return;
            Profile.Apps.RemoveAt(old); Profile.Apps.Insert(next, app); Save(); Build(); RefreshSettings();
        }
        void ProfileMenu(Button sender)
        {
            var menu = TrackedMenu();
            for (int i = 0; i < Config.Profiles.Count; i++)
            {
                int index = i;
                var item = new MenuItem { Header = Config.Profiles[i].Name, IsCheckable = true, IsChecked = i == Config.ActiveProfile };
                item.Click += delegate { SetProfile(index); }; menu.Items.Add(item);
            }
            menu.PlacementTarget = sender; menu.IsOpen = true;
        }
        internal ContextMenu CreateMoreMenu()
        {
            var menu = TrackedMenu();
            menu.Placement = PlacementMode.Custom;
            menu.CustomPopupPlacementCallback = MoreMenuPlacement;
            AddMenu(menu, "Personalizar…", OpenSettings);
            AddMenu(menu, "Adicionar aplicativo…", PickApps);
            menu.Items.Add(new Separator());
            if (Config.ShowPomodoro)
            {
                AddMenu(menu, (Pomodoro.Running ? "Pausar foco · " : "Iniciar foco · ") + Pomodoro.Display,
                    delegate { Pomodoro.Toggle(DateTime.UtcNow); UpdateWidgets(); });
                AddMenu(menu, "Reiniciar sessão de foco", delegate { Pomodoro.Reset(Config.FocusMinutes); UpdateWidgets(); });
            }
            if (Config.ShowBattery) AddMenu(menu, "Energia · " + Native.Battery(), delegate { Launch("ms-settings:powersleep"); });
            menu.Items.Add(new Separator());
            AddMenu(menu, "Visão de tarefas", delegate { SystemAction(ShellAction.TaskView); });
            AddMenu(menu, "Mostrar área de trabalho", delegate { SystemAction(ShellAction.Desktop); });
            AddMenu(menu, "Notificações e calendário", delegate { SystemAction(ShellAction.Notifications); });
            AddMenu(menu, "Bandeja original do Windows · 15 s", ShowNativeTray);
            menu.Items.Add(new Separator());
            AddMenu(menu, "Restaurar barra original", RestoreOriginal);
            AddMenu(menu, "Sair", Close); return menu;
        }
        internal static CustomPopupPlacement[] MoreMenuPlacement(Size popup, Size target, Point offset)
        { return new[] { new CustomPopupPlacement(new Point(target.Width - popup.Width, target.Height - popup.Height - 8), PopupPrimaryAxis.Vertical) }; }
        void MoreMenu(Button sender)
        { var menu = CreateMoreMenu(); menu.PlacementTarget = sender; menu.IsOpen = true; }
        void SystemAction(ShellAction action)
        {
            if (IsPreview) return;
            if (!ShellCommands.Execute(action)) MessageBox.Show("O Windows não abriu este controle. Use o atalho do teclado ou a opção Bandeja original do Windows.", "Aurora Dock", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        internal void ShowNativeTray()
        { if (!IsPreview && DockActive && replacement != null) { replacement.ShowNativeBriefly(); UpdateNativeVisibility();  } }
        public void RestoreOriginal()
        { Config.ReplaceTaskbar = false; if (replacement != null)
                {
                    try { replacement.SetEnabled(false, ReservedPixels); }
                    catch (Exception e) { Program.Log(e); RestoreShell(); TaskbarRecovery.EmergencyRestore(Store.DirectoryPath); }
                } UpdateNativeVisibility(); Save(); Build(); }
        void UpdateNativeVisibility()
        {
            nativeShowing = replacement != null && replacement.NativeShowing;
            Opacity = nativeShowing ? 0 : 1;
        }
        void SyncShell()
        {
            if (replacement == null || IsPreview || !DockActive) return;
            try { replacement.SetEnabled(Config.ReplaceTaskbar, ReservedPixels); }
            catch (Exception e)
            {
                Program.Log(e); Config.ReplaceTaskbar = false; Save();
                if (SuppressDialogs) throw;
                MessageBox.Show("A substituição da barra não foi ativada. A barra original foi mantida.\n\n" + e.Message, "Aurora Dock", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            UpdateNativeVisibility(); Position();
        }
        internal void RestoreShell()
        {
            if (replacement == null) return;
            try { replacement.Dispose(); }
            catch (Exception e) { Program.Log(e); }
            finally { replacement = null; }
        }
        public void SetProfile(int index)
        { Config.ActiveProfile = index; Save(); Build(); RefreshSettings(); }
        public void SwitchProfile(int direction)
        { SetProfile((Config.ActiveProfile + direction + Config.Profiles.Count) % Config.Profiles.Count); }
        void RefreshSettings() { if (Settings != null) Settings.RefreshApps(); }

        public void PickApps()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Title = "Adicionar aplicativos ou atalhos", Filter = "Aplicativos e atalhos|*.exe;*.lnk;*.url;*.appref-ms|Todos os arquivos|*.*", Multiselect = true };
            if (dialog.ShowDialog(Settings != null ? (Window)Settings : this) == true) AddPaths(dialog.FileNames);
        }
        public void AddPaths(IEnumerable<string> paths)
        {
            int count = 0;
            foreach (string path in paths)
            {
                if ((!File.Exists(path) && !Directory.Exists(path)) || Profile.Apps.Any(a => String.Equals(a.Target, path, StringComparison.OrdinalIgnoreCase)) || Profile.Apps.Count >= 40) continue;
                Profile.Apps.Add(new DockApp(Path.GetFileNameWithoutExtension(path), path, Directory.Exists(path) ? "\uE8B7" : "\uE8A5", Profile.Accent)); count++;
            }
            if (count == 0) return;
            Save(); Build(); RefreshSettings();
        }
        /// <summary>Abre o destino escolhido pelo usuário usando a associação de shell do Windows.</summary>
        public void Launch(string target)
        {
            if (IsPreview) return;
            try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
            catch (Exception e)
            {
                if (!(e is System.ComponentModel.Win32Exception) && !(e is InvalidOperationException) && !(e is System.IO.IOException)) throw;
                MessageBox.Show("Não foi possível abrir este atalho. Confira se o aplicativo está instalado.\n\n" + target, "Aurora Dock", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        public bool Save()
        {
            try { Store.Save(Config); return true; }
            catch (Exception e)
            {
                if (!(e is IOException) && !(e is UnauthorizedAccessException)) throw;
                MessageBox.Show("Não foi possível salvar as configurações.\n" + e.Message, "Aurora Dock", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
        }

        void Magnify(Point pointer)
        {
            if (!DockActive || hidden || openMenus > 0) return;
            double radius = (Config.IconSize + 24) * 2.5;
            foreach (AppVisual v in visuals)
            {
                v.Center = v.Button.TranslatePoint(new Point(v.Button.ActualWidth / 2, 0), apps).X;
                double distance = Math.Abs(pointer.X - v.Center);
                v.Zoom.Target = Config.Magnify && distance < radius ? 1 + (MaximumIconScale - 1) * .5 * (1 + Math.Cos(Math.PI * distance / radius)) : 1;
            }
            // Push slots symmetrically without invalidating Measure/Arrange.
            double total = visuals.Sum(v => Config.IconSize * (v.Zoom.Target - 1));
            double offset = -total / 2;
            foreach (AppVisual v in visuals) { double extra = Config.IconSize * (v.Zoom.Target - 1); v.X.Target = offset + extra / 2; offset += extra; }
            motion.Wake();
        }
        void ResetMagnify()
        { foreach (AppVisual v in visuals) { v.Zoom.Target = 1; v.X.Target = 0; v.Press.Target = 1; } tipFade.Target = 0; if (DockActive) motion.Wake(); }
        void Bounce(AppVisual item) { item.Y.Target = 0; item.Y.Velocity = -220; item.Dot.Opacity = 1; motion.Wake(); }
        bool RenderMotion(double dt)
        {
            bool moving = slide.Step(dt); dockSlide.Y = slide.Value;
            foreach (AppVisual v in visuals)
            {
                moving |= v.Zoom.Step(dt) | v.Press.Step(dt) | v.X.Step(dt) | v.Y.Step(dt);
                // Clamp the rendered values too: springs can overshoot targets during zoom and bounce.
                double scale = Math.Max(.85, Math.Min(MaximumIconScale, v.Zoom.Value * v.Press.Value));
                v.Scale.ScaleX = v.Scale.ScaleY = scale;
                v.Translate.X = v.X.Value;
                v.Translate.Y = Math.Max((Config.IconSize + 8) * scale - (CapsuleHeight - 10) + 4, Math.Min(0, v.Y.Value));
            }
            moving |= tipFade.Step(dt);
            if (floatingTip != null && floatingTip.IsOpen)
            {
                if (tooltipOwner != null)
                {
                    Point center = tooltipOwner.Button.TranslatePoint(new Point(tooltipOwner.Button.ActualWidth / 2, 0), this);
                    tipX.Target = Math.Max(0, Math.Min(ActualWidth - tipCapsule.DesiredSize.Width, center.X + tooltipOwner.X.Value - tipCapsule.DesiredSize.Width / 2));
                }
                double blend = 1 - Math.Exp(-18 * dt);
                tipX.Value += (tipX.Target - tipX.Value) * blend;
                if (Math.Abs(tipX.Target - tipX.Value) > .1) moving = true; else tipX.Value = tipX.Target;
                tipCapsule.Opacity = Math.Max(0, Math.Min(1, tipFade.Value));
                tipTranslate.Y = (1 - tipCapsule.Opacity) * 4;
                floatingTip.HorizontalOffset = tipX.Value;
                if (!moving && tipFade.Target == 0) floatingTip.IsOpen = false;
            }
            if (!DockActive && !moving) { Hide();  }
            return moving;
        }
        void ShowTip(AppVisual visual)
        {
            if (!DockActive || openMenus > 0) return;
            tooltipOwner = visual;
            if (floatingTip == null)
            {
                tipText = new TextBlock { FontSize = 12, MaxWidth = 300, TextTrimming = TextTrimming.CharacterEllipsis };
                tipCapsule = new Border { Child = tipText, CornerRadius = new CornerRadius(13), Padding = new Thickness(12, 7, 12, 7), BorderThickness = new Thickness(1), Opacity = 0, RenderTransform = tipTranslate };
                UiTheme.Use(tipCapsule, Border.BackgroundProperty, "BrushSurfacePrimary"); UiTheme.Use(tipCapsule, Border.BorderBrushProperty, "BrushBorderSubtle");
                floatingTip = new Popup { Child = tipCapsule, PlacementTarget = this, Placement = PlacementMode.Relative, AllowsTransparency = true, StaysOpen = true, IsHitTestVisible = false };
            }
            tipText.Text = visual.Window == null ? visual.App.Name : visual.Window.Title;
            tipCapsule.Measure(new Size(330, 80));
            Point center = visual.Button.TranslatePoint(new Point(visual.Button.ActualWidth / 2, 0), this);
            tipX.Target = Math.Max(0, Math.Min(ActualWidth - tipCapsule.DesiredSize.Width, center.X - tipCapsule.DesiredSize.Width / 2));
            if (!floatingTip.IsOpen) tipX.Snap(tipX.Target);
            floatingTip.VerticalOffset = AppTipTop(surface.TranslatePoint(new Point(0, 0), this).Y, tipCapsule.DesiredSize.Height);
            tipFade.Target = 1; floatingTip.IsOpen = true; motion.Wake();
        }
        void HideTip(AppVisual visual) { if (tooltipOwner == visual) { tipFade.Target = 0; motion.Wake(); } }
        internal static double AppTipTop(double capsuleTop, double tipHeight) { return capsuleTop - tipHeight - 8; }
        void CloseTip() { if (floatingTip != null) floatingTip.IsOpen = false; tooltipOwner = null; tipFade.Snap(0); if (tipCapsule != null) tipCapsule.Opacity = 0; }

        void Tick()
        {
            if (closing || !DockActive) return;
            if (replacement != null)
            {
                replacement.Tick(ReservedPixels); UpdateNativeVisibility();
                if (replacement.RestoreRequested && Config.ReplaceTaskbar) { Config.ReplaceTaskbar = false; Save(); Build(); }
            }
            RefreshVisibility();

        }
        void QueueVisibility()
        {
            if (closing || visibilityQueued) return;
            visibilityQueued = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate
            { visibilityQueued = false; if (!closing && DockActive && IsLoaded) RefreshVisibility(); }));
        }
        void RefreshVisibility(bool dismissElapsed = false)
        {
            if (closing || !DockActive || nativeShowing) return;
            activeMenus.RemoveWhere(menu => !menu.IsOpen); openMenus = activeMenus.Count;
            bool pointer = Native.PointerNear(hidden ? (FrameworkElement)hint : surface);
            bool? desktop = Native.DesktopForeground(new WindowInteropHelper(this).Handle);
            bool fullscreen = desktop.HasValue ? Native.ForegroundFullscreen() : fullscreenActive;
            ApplyVisibility(desktop.HasValue ? !desktop.Value : applicationActive, pointer, dismissElapsed, fullscreen);
            if (!OverlayOpen) { Topmost = true; Native.KeepTopmost(this); }
        }
        /// <summary>Aplica a política desktop/aplicativo, respeitando interação e prazo de recolhimento.</summary>
        internal void ApplyVisibility(bool application, bool pointer, bool dismissElapsed, bool fullscreen = false)
        {
            if (fullscreenActive != fullscreen) { dismiss.Stop(); dismissAt = null; }
            fullscreenActive = fullscreen;
            bool enteringApplication = application && !applicationActive;
            applicationActive = application;
            if (!application) keyboardRevealUntil = DateTime.MinValue;
            if (!application || !Config.AutoHide || pointer || OverlayOpen)
            { dismiss.Stop(); dismissAt = null; Reveal(); return; }
            if (dismissElapsed || enteringApplication || (dismissAt.HasValue && DateTime.UtcNow >= dismissAt.Value)) CollapseDock(); else ScheduleDismiss();
        }
        void ScheduleDismiss()
        {
            if (!closing && DockActive && applicationActive && Config.AutoHide && !hidden && !OverlayOpen)
            {
                if (!dismissAt.HasValue)
                    dismissAt = DateTime.UtcNow.AddMilliseconds(Math.Max(fullscreenActive ? 2000 : 300, (keyboardRevealUntil - DateTime.UtcNow).TotalMilliseconds));
                if (!dismiss.IsEnabled)
                {
                    dismiss.Interval = TimeSpan.FromMilliseconds(Math.Max(1, (dismissAt.Value - DateTime.UtcNow).TotalMilliseconds));
                    dismiss.Start();
                }
            }
        }
        void StopEdgeTrigger() { if (edgeTrigger != null) { edgeTrigger.Dispose(); edgeTrigger = null; } }
        void UpdateEdgeTrigger()
        {
            if (IsPreview || closing || !DockActive || !hidden || hint == null || !IsLoaded || !hint.IsVisible || hint.ActualWidth < 1 || hint.ActualHeight < 1) return;
            if (edgeTrigger == null) edgeTrigger = new EdgeMouseTrigger(delegate
            { Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate { if (!closing && DockActive && hidden) Reveal(); })); });
            Point start = hint.PointToScreen(new Point(0, 0)), end = hint.PointToScreen(new Point(hint.ActualWidth, hint.ActualHeight));
            edgeTrigger.Indicator = new Rect(start, end);
            var bounds = Forms.Screen.PrimaryScreen.Bounds;
            edgeTrigger.Monitor = new Rect(bounds.Left, bounds.Top, bounds.Width, bounds.Height);
        }
        void UpdateWindowRegion()
        {
            if (IsPreview || closing || !DockActive || root == null || surface == null || hint == null) return;
            var source = PresentationSource.FromVisual(this);
            if (source == null || source.CompositionTarget == null) return;
            FrameworkElement shape = hidden ? hint : surface;
            if (shape.ActualWidth <= 0 || shape.ActualHeight <= 0) return;
            Point origin = shape.TranslatePoint(new Point(0, 0), this);
            // Keep the window's final capsule clip fixed while the contents animate inside it.
            if (!hidden) origin.Y -= revealTranslate.Y;
            var matrix = source.CompositionTarget.TransformToDevice;
            var rect = new Rect(Math.Round(origin.X * matrix.M11), Math.Round(origin.Y * matrix.M22),
                Math.Round(shape.ActualWidth * matrix.M11), Math.Round(shape.ActualHeight * matrix.M22));
            double radius = hidden ? hint.CornerRadius.TopLeft : surface.CornerRadius.TopLeft;
            double rx = radius * matrix.M11, ry = radius * matrix.M22;
            if (rect == lastRegion && rx == regionRadiusX && ry == regionRadiusY) return;
            if (Native.SetRoundedRegion(new WindowInteropHelper(this).Handle, rect, rx, ry))
            { lastRegion = rect; regionRadiusX = rx; regionRadiusY = ry; }
        }
        void StopRevealAnimation()
        {
            revealTranslate.BeginAnimation(TranslateTransform.YProperty, null); revealTranslate.Y = 0;
            if (capsuleLayer != null) { capsuleLayer.BeginAnimation(UIElement.OpacityProperty, null); capsuleLayer.Opacity = 1; }
        }
        void AnimateReveal()
        {
            StopRevealAnimation(); if (IsPreview) return;
            var duration = TimeSpan.FromMilliseconds(120);
            var movement = new DoubleAnimation(CapsuleHeight, 0, duration) { EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut } };
            movement.Completed += delegate { if (!closing) { StopRevealAnimation(); UpdateWindowRegion();  } };
            revealTranslate.BeginAnimation(TranslateTransform.YProperty, movement);
            capsuleLayer.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, duration) { EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut } });
        }
        void ShowDesktop()
        {
            if (IsPreview) return;
            SystemAction(ShellAction.Desktop);
            // Win+D is a shell toggle: Windows keeps its own minimize/restore list.
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Show(); Reveal(); Native.KeepTopmost(this); QueueVisibility();
        }
        void UpdateWidgets()
        {
            if (clockTime != null) { SetText(clockTime, sampledTime.ToString("HH:mm")); SetText(clockDate, sampledTime.ToString("ddd, d MMM", CultureInfo.GetCultureInfo("pt-BR"))); }
            if (focusTime != null) { SetText(focusTime, Pomodoro.Display); SetText(focusState, Pomodoro.Running ? "\u23F8  em foco" : Pomodoro.RemainingSeconds <= 0 ? "concluído" : "\u25B6  foco"); }
            if (batteryText != null) SetText(batteryText, sampledBattery);
            if (focusProgress != null)
            {
                focusTrack.Visibility = focusProgress.Visibility = Config.ShowPomodoro && Pomodoro.Running ? Visibility.Visible : Visibility.Collapsed;
                ((ScaleTransform)focusProgress.RenderTransform).ScaleX = Math.Max(.025, 1 - Pomodoro.RemainingSeconds / Pomodoro.DurationSeconds);
            }
        }
        void RefreshWindows(List<OpenWindow> snapshot)
        {
            windows = snapshot;
            var unpinned = windows.Where(w => !Profile.Apps.Any(a => Match(a, w))).GroupBy(w => String.IsNullOrEmpty(w.Path) ? w.Handle.ToString() : w.Path, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).Take(8).ToList();
            string next = Config.ShowRunning ? String.Join(";", unpinned.Select(w => w.Handle + w.Title)) : "";
            if (next != signature)
            {
                CloseTip();
                foreach (AppVisual v in visuals.Where(v => v.Window != null).ToList()) { apps.Children.Remove(v.Button); visuals.Remove(v); }
                if (Config.ShowRunning)
                {
                    foreach (OpenWindow w in unpinned)
                    {
                        var a = new DockApp(w.Title, w.Path, "\uE737", "#A3C7FF"); AddAppVisual(a, w);
                    }
                }
                signature = next;
            }
            IntPtr active = Native.GetForegroundWindow();
            foreach (AppVisual v in visuals)
            {
                bool foreground = v.Window != null ? v.Window.Handle == active : windows.Any(w => Match(v.App, w) && w.Handle == active);
                v.Dot.Opacity = v.Window != null || windows.Any(w => Match(v.App, w)) ? 1 : 0;
                v.Dot.Width = foreground ? 12 : 4;
            }
        }

        static void SetText(TextBlock text, string value) { if (text != null && text.Text != value) text.Text = value; }
        void StartSampling()
        {
            if (IsPreview || !DockActive) return;
            int generation = ++sampleGeneration;
            sampler.Start(delegate(DateTime now, string battery, List<OpenWindow> snapshot)
            {
                if (Dispatcher.HasShutdownStarted) return;
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (closing || !DockActive || generation != sampleGeneration) return;
                    sampledTime = now; sampledBattery = battery;
                    if (Pomodoro.Tick(DateTime.UtcNow))
                    {
                        if (tray != null) { tray.BalloonTipTitle = "Hora de uma pausa"; tray.BalloonTipText = "Seu período de foco terminou. Respire e descanse um pouco."; tray.ShowBalloonTip(6000); }
                        System.Media.SystemSounds.Asterisk.Play();
                    }

                    UpdateWidgets(); if (snapshot != null) RefreshWindows(snapshot);
                }));
            });
        }
        /// <summary>Alterna a sessão ativa, coordenando barra original, widgets e animação.</summary>
        public void SetDockActive(bool enabled)
        {
            if (closing || dockActive == enabled) return;
            dockActive = enabled; CloseMenus(); CloseTip();
            if (!enabled)
            {
                dismissAt = null;
                if (volumeFlyout != null) volumeFlyout.Close();
                dismiss.Stop(); StopRevealAnimation(); StopEdgeTrigger();
                pulse.Stop(); sampler.Stop(); sampleGeneration++;
                resumeFocus = Pomodoro.Running; if (resumeFocus) Pomodoro.Toggle(DateTime.UtcNow);
                if (replacement != null) replacement.SetEnabled(false, ReservedPixels);
                nativeShowing = false; Opacity = 1;
                ResetMagnify(); slide.Target = ExpandedHeight + 16;
                if (IsPreview || !IsVisible) { slide.Snap(slide.Target); motion.Stop(); Hide(); } else motion.Wake();
            }
            else
            {
                if (resumeFocus) { Pomodoro.Toggle(DateTime.UtcNow); resumeFocus = false; }
                if (!IsPreview) { Show(); Reveal(); if (replacement == null) replacement = new TaskbarReplacement(Store.DirectoryPath); SyncShell(); pulse.Start(); StartSampling(); }
                slide.Target = 0; if (IsPreview) slide.Snap(0); else motion.Wake();
            }
            if (!DockActive && !IsPreview && !IsVisible) motion.Stop();
            UpdateTray(); if (Settings != null) Settings.UpdateActiveState();
        }
        /// <summary>Reaplica posição e serviços sem descartar as preferências do usuário.</summary>
        public void RestartDock()
        {
            if (closing) return;

            Position(); if (DockActive) { SyncShell(); }
        }
        /// <summary>Posiciona a doca no monitor principal e sincroniza a geometria com o DPI.</summary>
        public void Position()
        {
            if (root == null) return;
            var screen = Forms.Screen.PrimaryScreen;
            var source = PresentationSource.FromVisual(this);
            double dx = 1, dy = 1;
            if (source != null) { dx = source.CompositionTarget.TransformFromDevice.M11; dy = source.CompositionTarget.TransformFromDevice.M22; }
            var area = hidden || (Config.ReplaceTaskbar && (IsPreview || (replacement != null && replacement.Enabled))) ? screen.Bounds : screen.WorkingArea;
            double available = area.Width * dx;
            MaxWidth = Math.Max(320, available - 12);
            if (appScroll != null) appScroll.MaxWidth = Math.Max(74, Math.Min(900, available - (Config.ShowClock ? (Config.MinimalMode ? 53 : 87) : 0) - (!Config.MinimalMode && Config.ShowPomodoro ? 98 : 0) - (!Config.MinimalMode && Config.ShowBattery ? 94 : 0) - (Config.MinimalMode ? 273 : 338)));
            double width = ActualWidth > 0 ? ActualWidth : Width;
            if (double.IsNaN(width)) width = 850;
            Left = area.Left * dx + (available - Math.Min(width, MaxWidth)) / 2;
            Top = area.Bottom * dy - Height - 1;
        }
        internal void CollapseDock()
        {
            if (hidden) return;
            dismissAt = null;
            dismiss.Stop(); StopRevealAnimation();
            motion.Stop(); CloseTip(); foreach (AppVisual v in visuals) { v.Zoom.Snap(1); v.Press.Snap(1); v.X.Snap(0); v.Y.Snap(0); v.Scale.ScaleX = v.Scale.ScaleY = 1; v.Translate.X = v.Translate.Y = 0; }

            hidden = true; Topmost = true; surface.Visibility = Visibility.Collapsed; bar.Visibility = Visibility.Collapsed; hint.Visibility = Visibility.Visible; root.Margin = new Thickness(12, 0, 12, 2);
            Height = 12; Position(); UpdateLayout(); UpdateWindowRegion(); UpdateEdgeTrigger();
            if (!IsPreview) Native.KeepTopmost(this);
        }
        public void Reveal()
        {
            if (!hidden) return;
            dismiss.Stop(); dismissAt = null;
            StopEdgeTrigger();
            lastHover = DateTime.UtcNow; Topmost = true;
            hidden = false; surface.Visibility = Visibility.Visible; bar.Visibility = Visibility.Visible; hint.Visibility = Visibility.Collapsed; root.Margin = new Thickness(12, 0, 12, 10);
            Height = ExpandedHeight; Position(); UpdateLayout(); UpdateWindowRegion(); AnimateReveal();
            if (!IsPreview) Native.KeepTopmost(this);
            ScheduleDismiss();
        }
        internal void ToggleReveal()
        {
            if (!DockActive) { SetDockActive(true); Reveal(); return; }
            if (hidden || !applicationActive)
            {
                if (hidden && applicationActive) keyboardRevealUntil = DateTime.UtcNow.AddSeconds(2);
                Reveal();
            }
            else if (!OverlayOpen) CollapseDock();
        }

        public void OpenSettings()
        {
            if (DockActive) Reveal();
            if (Settings != null) { Settings.Activate(); return; }
            Settings = new SettingsWindow(this);
            Settings.Closed += delegate { Settings = null; lastHover = DateTime.UtcNow; };
            Settings.Show(); Settings.Activate();
        }
        void UpdateTray()
        {
            if (tray == null) return;
            tray.ContextMenuStrip.Items[0].Text = DockActive ? "Desativar Doca" : "Ativar Doca";
            tray.Text = "Aurora Dock · " + (DockActive ? "Ativa" : "Pausada") + (HotKeyAvailable ? " · Ctrl+Alt+D" : " · Atalho indisponível");
        }
        void CreateTray()
        {
            tray = new Forms.NotifyIcon { Text = "Aurora Dock · Ctrl+Alt+D", Visible = true };
            try { tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location); }
            catch (ArgumentException) { tray.Icon = System.Drawing.SystemIcons.Application; }
            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("Desativar Doca", null, delegate { Dispatcher.BeginInvoke(new Action(delegate { SetDockActive(!DockActive); })); });
            menu.Items.Add("Configurações...", null, delegate { Dispatcher.BeginInvoke(new Action(OpenSettings)); });
            menu.Items.Add("Reiniciar Doca", null, delegate { Dispatcher.BeginInvoke(new Action(RestartDock)); });
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("Sair", null, delegate { Dispatcher.BeginInvoke(new Action(Close)); });
            menu.ShowImageMargin = false; menu.Opening += delegate { TrayTheme.Apply(menu); UpdateTray(); };
            tray.ContextMenuStrip = menu;
            // MouseClick fires once for a single left click; the second click of a double-click
            // does not issue another toggle (unlike handling both Click and DoubleClick).
            tray.MouseClick += delegate(object sender, Forms.MouseEventArgs e) { if (e.Button == Forms.MouseButtons.Left) Dispatcher.BeginInvoke(new Action(delegate { SetDockActive(!DockActive); })); };
            TrayTheme.Apply(menu); UpdateTray();
        }
    }
}
