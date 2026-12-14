using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AuroraDock
{
    internal static class UxTests
    {
        static void CheckIconRedraws(string directory, Action<bool, string> check)
        {
            var config = DockConfig.Defaults(); config.ShowRunning = false;
            config.Profiles[0].Apps.Clear();
            config.Profiles[0].Apps.Add(new DockApp("Explorer", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\uE8B7", "#84A7FF"));
            config.Profiles[0].Apps.Add(new DockApp("Notepad", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "notepad.exe"), "\uE70B", "#84A7FF"));
            config.Profiles[0].Apps.Add(new DockApp("Fallback", Path.Combine(directory, "missing-icon.exe"), "\uE8A5", "#84A7FF"));
            var dock = new DockWindow(config, new ConfigStore(Path.Combine(directory, "icon-redraws")), true);
            var baseline = new System.Collections.Generic.Dictionary<string, byte[]>();
            bool visible = true, stable = true, contentVisible = true;
            try
            {
                for (int cycle = 0; cycle < 24; cycle++)
                {
                    config.LightTheme = cycle % 2 == 0; config.IconSize = cycle % 4 < 2 ? 30 : 58;
                    dock.Build();
                    var root = (FrameworkElement)dock.Content;
                    root.Measure(new Size(1000, dock.ExpandedHeight));
                    root.Arrange(new Rect(0, 0, Math.Min(1000, root.DesiredSize.Width), dock.ExpandedHeight)); root.UpdateLayout();
                    var bar = (FrameworkElement)typeof(DockWindow).GetField("bar", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(dock);
                    int width = (int)Math.Ceiling(root.RenderSize.Width), height = (int)Math.Ceiling(root.RenderSize.Height);
                    var composed = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
                    composed.Render(root);
                    var foreground = new byte[width * height * 4]; composed.CopyPixels(foreground, width * 4, 0);
                    bar.Visibility = Visibility.Hidden;
                    var background = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
                    background.Render(root);
                    var empty = new byte[foreground.Length]; background.CopyPixels(empty, width * 4, 0);
                    bar.Visibility = Visibility.Visible;
                    contentVisible &= Enumerable.Range(0, foreground.Length).Count(p => foreground[p] != empty[p]) > 500;
                    var visuals = (IEnumerable)typeof(DockWindow).GetField("visuals", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(dock);
                    int index = 0;
                    foreach (var visual in visuals)
                    {
                        var icon = ((Border)visual.GetType().GetField("Icon").GetValue(visual)).Child;
                        icon.Measure(new Size(config.IconSize, config.IconSize));
                        icon.Arrange(new Rect(0, 0, config.IconSize, config.IconSize)); icon.UpdateLayout();
                        var bitmap = new RenderTargetBitmap(config.IconSize, config.IconSize, 96, 96, PixelFormats.Pbgra32);
                        bitmap.Render(icon);
                        var pixels = new byte[config.IconSize * config.IconSize * 4]; bitmap.CopyPixels(pixels, config.IconSize * 4, 0);
                        visible &= Enumerable.Range(0, pixels.Length / 4).Any(p => pixels[p * 4 + 3] != 0);
                        string key = config.LightTheme + ":" + config.IconSize + ":" + index++;
                        byte[] previous;
                        if (baseline.TryGetValue(key, out previous)) stable &= previous.SequenceEqual(pixels);
                        else baseline[key] = pixels;
                    }
                    visible &= index == 3;
                }
            }
            finally { dock.Close(); }
            check(visible && stable, "ícones nativos e fallback preservam pixels visíveis em 24 reconstruções, dois temas e tamanhos");
            check(contentVisible, "barra completa mantém conteúdo visível acima do fundo em 24 reconstruções sem recorte redundante");
        }
        static double Channel(byte value) { double s = value / 255.0; return s <= .04045 ? s / 12.92 : Math.Pow((s + .055) / 1.055, 2.4); }
        static double Luminance(Brush brush) { var c = ((SolidColorBrush)brush).Color; return .2126 * Channel(c.R) + .7152 * Channel(c.G) + .0722 * Channel(c.B); }
        static double Contrast(string first, string second)
        { double a = Luminance(UiTheme.Get(first)), b = Luminance(UiTheme.Get(second)); return (Math.Max(a, b) + .05) / (Math.Min(a, b) + .05); }
        public static void Run(string directory, Action<bool, string> check)
        {
            CheckIconRedraws(directory, check);
            foreach (double dt in new[] { 1.0 / 30, 1.0 / 60, 1.0 / 144, .5 })
            {
                var spring = new SpringValue(1); spring.Target = 1.42;
                bool active = true;
                for (int i = 0; i < 2000 && active; i++) active = spring.Step(dt);
                check(!active && spring.Value == 1.42 && spring.Velocity == 0, "mola converge e entra em repouso com intervalo " + dt.ToString("0.0000"));
                spring.Target = .9; spring.Velocity = -220;
                for (int i = 0; i < 2000; i++) spring.Step(dt);
                check(!Double.IsNaN(spring.Value) && Math.Abs(spring.Value - .9) < .001, "mola mantém estabilidade após impulso e frame atrasado " + dt.ToString("0.0000"));
            }
            var delayed = new SpringValue(0); delayed.Target = 1; delayed.Step(2);
            var clamped = new SpringValue(0); clamped.Target = 1; clamped.Step(.05);
            check(delayed.Value == clamped.Value, "deltaTime limitado a 50 ms");
            using (var engine = new SpringEngine(delegate { return false; }))
            { engine.Wake(); check(engine.Running, "motor registra Rendering ao despertar"); engine.Step(1.0 / 60); check(!engine.Running, "motor remove Rendering automaticamente ao atingir repouso"); engine.Wake(); engine.Stop(); check(!engine.Running, "motor remove Rendering ao pausar"); }
            foreach (bool light in new[] { false, true })
            {
                UiTheme.Apply(light);
                var surfaces = new[] { "BrushSurfacePrimary", "BrushSurfaceCard", "BrushSurfaceInput", "BrushSurfaceHover", "BrushSurfacePressed" };
                var texts = new[] { "BrushTextPrimary", "BrushTextSecondary", "BrushTextMuted" };
                double minimum = texts.SelectMany(t => surfaces.Select(b => Contrast(t, b))).Min();
                check(minimum >= 4.5 && Contrast("BrushTextOnAccent", "BrushAccent") >= 4.5, "contraste AA de todos os tokens de texto: tema " + (light ? "claro" : "escuro") + " (mínimo " + minimum.ToString("0.00") + ":1)");
                RenderControls(directory, light);
            }
            var changing = new TextBlock(); var host = new Window { Content = changing, ShowInTaskbar = false }; new System.Windows.Interop.WindowInteropHelper(host).EnsureHandle(); UiTheme.Use(changing, TextBlock.ForegroundProperty, "BrushTextPrimary");
            UiTheme.Apply(false); Color dark = ((SolidColorBrush)changing.Foreground).Color;
            UiTheme.Apply(true); check(((SolidColorBrush)changing.Foreground).Color != dark, "DynamicResource atualiza controles existentes sem recriá-los");
            UiTheme.Apply(false);
            host.Close();
            var nestedText = new TextBlock { Text = "Página recolhida", Foreground = UiTheme.Get("BrushTextMuted") };
            var nestedCard = new Border { Background = UiTheme.Get("BrushSurfaceCard"), Child = new Button { Content = nestedText } };
            var nestedHost = new Window { Content = new ScrollViewer { Content = nestedCard }, ShowInTaskbar = false };
            UiTheme.BindTree(nestedHost); new System.Windows.Interop.WindowInteropHelper(nestedHost).EnsureHandle();
            UiTheme.Apply(true);
            check(Object.ReferenceEquals(nestedText.Foreground, UiTheme.Get("BrushTextMuted")) && Object.ReferenceEquals(nestedCard.Background, UiTheme.Get("BrushSurfaceCard")),
                "tema atualiza cartões e conteúdo de botões dentro de ScrollViewer antes de gerar templates");
            nestedHost.Close(); UiTheme.Apply(false);
            var config = DockConfig.Defaults(); config.VividWidgets = true;
            var store = new ConfigStore(Path.Combine(directory, "widget-style")); store.Save(config);
            check(store.Load().VividWidgets, "estilo de widgets persiste no XML");
            VerifyAltGesture(check);
            VerifyDockBounds(directory, check);
            VerifyFullscreenPolicy(check);
            VerifyNativeRegions(check);
            VerifyVolume(check);
            VerifyDismissLoops(directory, check);
            VerifyDockColors(directory, check);
        }
        static void VerifyAltGesture(Action<bool, string> check)
        {
            var tap = new AltTapGesture();
            tap.Process(0xA4, true, false, false, 0); bool first = tap.Process(0xA4, false, false, false, 80);
            tap.Process(0xA4, true, false, false, 160); bool second = tap.Process(0xA4, false, false, false, 220);
            check(!first && second, "dois toques rápidos em Alt acionam uma única revelação");
            tap.Reset(); tap.Process(0x12, true, false, false, 0); tap.Process(0x09, true, false, false, 10);
            tap.Process(0x09, false, false, false, 30); tap.Process(0x12, false, false, false, 50);
            tap.Process(0x12, true, false, false, 100);
            check(!tap.Process(0x12, false, false, false, 150), "Alt+Tab seguido de Alt não dispara a doca");
            tap.Reset(); tap.Process(0x12, true, false, false, 0); tap.Process(0x73, true, false, false, 10);
            tap.Process(0x12, false, false, false, 50); tap.Process(0x12, true, false, false, 100);
            check(!tap.Process(0x12, false, false, false, 150), "Alt+F4 seguido de Alt não dispara a doca");
            tap.Reset(); tap.Process(0x12, true, false, false, 0); tap.Process(0x12, true, false, false, 100);
            tap.Process(0x12, false, false, false, 500); tap.Process(0x12, true, false, false, 550);
            check(!tap.Process(0x12, false, false, false, 600), "Alt mantido e repetição automática não contam como dois toques");
            tap.Reset(); tap.Process(0xA5, true, false, true, 0); tap.Process(0xA5, false, false, true, 50);
            tap.Process(0xA5, true, false, false, 100);
            check(!tap.Process(0xA5, false, false, false, 150), "AltGr e combinações com modificadores não acionam a doca");
            tap.Reset(); tap.Process(0x12, true, true, false, 0); tap.Process(0x12, false, true, false, 50);
            tap.Process(0x12, true, false, false, 100);
            check(!tap.Process(0x12, false, false, false, 150), "entrada injetada não participa do gesto Alt duplo");
            tap.Reset(); tap.Process(0x12, true, false, false, 0); tap.Process(0x12, false, false, false, 50);
            tap.Process(0x12, true, false, false, 600);
            check(!tap.Process(0x12, false, false, false, 650), "toques espaçados em Alt preservam comportamento normal");
            var legacy = DockConfig.Defaults(); legacy.InteractionVersion = 0; legacy.AutoHide = false; legacy.Normalize();
            check(legacy.AutoHide, "migração ativa barrinha e ocultação automática uma única vez");
            legacy.AutoHide = false; legacy.Normalize(); check(!legacy.AutoHide, "alteração posterior da ocultação automática é respeitada");
        }
        static object Field(object instance, string name)
        { return instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(instance); }
        static object Invoke(DockWindow dock, string name, params object[] arguments)
        { return typeof(DockWindow).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(dock, arguments); }
        static void VerifyDockBounds(string directory, Action<bool, string> check)
        {
            foreach (int size in new[] { 30, 36, 58 })
            foreach (bool light in new[] { false, true })
            {
                var config = DockConfig.Defaults(); config.IconSize = size; config.LightTheme = light; config.ShowRunning = false;
                var dock = new DockWindow(config, new ConfigStore(Path.Combine(directory, "bounds")), true);
                new System.Windows.Interop.WindowInteropHelper(dock).EnsureHandle();
                var root = (FrameworkElement)dock.Content;
                root.Measure(new Size(1600, dock.ExpandedHeight)); root.Arrange(new Rect(0, 0, root.DesiredSize.Width, dock.ExpandedHeight)); root.UpdateLayout();
                var surface = (Border)Field(dock, "surface"); var apps = (StackPanel)Field(dock, "apps");
                var items = ((IEnumerable)Field(dock, "visuals")).Cast<object>().ToArray();
                bool contained = true, separated = true;
                foreach (object selected in new[] { items.First(), items.Last() })
                {
                    var button = (Button)Field(selected, "Button");
                    Invoke(dock, "Magnify", button.TranslatePoint(new Point(button.ActualWidth / 2, 0), apps));
                    Invoke(dock, "Bounce", selected);
                    for (int frame = 0; frame < 100; frame++)
                    {
                        Invoke(dock, "RenderMotion", 1.0 / 60);
                        Rect capsule = surface.TransformToAncestor(root).TransformBounds(new Rect(surface.RenderSize));
                        double previousRight = Double.NegativeInfinity;
                        foreach (object item in items)
                        {
                            var icon = (FrameworkElement)Field(item, "Icon");
                            Rect bounds = icon.TransformToAncestor(root).TransformBounds(new Rect(icon.RenderSize));
                            contained &= bounds.Top >= capsule.Top + 3.9 && bounds.Bottom <= capsule.Bottom - 3.9;
                            separated &= bounds.Left >= previousRight - .1; previousRight = bounds.Right;
                        }
                        if (size == 36 && frame == 15 && selected == items.First())
                        {
                            var ring = (Border)Field(selected, "Icon"); ring.BorderBrush = UiTheme.Get("BrushDockRing"); ring.Background = UiTheme.Get("BrushDockHover");
                            Program.Capture(root, root.ActualWidth, dock.ExpandedHeight, light ? "dock-hover-light.png" : "dock-hover-dark.png", false);
                        }
                    }
                }
                check(contained && separated, "aro, zoom e impulso contidos e ícones separados: " + size + " px, " + (light ? "claro" : "escuro"));
                var clock = ((StackPanel)Field(dock, "widgets")).Children.OfType<Button>().Last();
                check(clock.ToolTip == null && !ToolTipService.GetIsEnabled(clock), "relógio sem tooltip: " + size + " px, " + (light ? "claro" : "escuro"));
                var menu = dock.CreateMoreMenu(); check(!menu.StaysOpen && menu.Focusable, "menu permite light dismiss e foco de teclado");
                dock.ApplyVisibility(true, false, true); dock.ToggleReveal(); bool revealed = dock.Height == dock.ExpandedHeight && dock.DockActive;
                dock.ToggleReveal();
                check(revealed && dock.Height == 12 && dock.DockActive && (int)typeof(DockWindow).GetProperty("ReservedPixels", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(dock, null) == 0,
                    "gesto mostra/recolhe em fullscreen sem pausar e sem reservar espaço");
                dock.ApplyVisibility(false, false, true); dock.ToggleReveal();
                check(dock.Height == dock.ExpandedHeight, "somente desktop mantém a doca fixa mesmo após Alt duplo");
                dock.ApplyVisibility(true, false, false);
                check(dock.Height == 12, "troca do desktop para qualquer aplicativo mostra apenas o LED");
                dock.ApplyVisibility(true, true, false);
                check(dock.Height == dock.ExpandedHeight, "passar no LED revela a doca sobre aplicativo normal ou fullscreen");
                dock.ApplyVisibility(true, false, false);
                check(dock.Height == dock.ExpandedHeight && ((System.Windows.Threading.DispatcherTimer)Field(dock, "dismiss")).IsEnabled,
                    "saída do ponteiro aguarda 300ms antes de recolher");
                dock.ApplyVisibility(true, false, false, true);
                double fullscreenWait = ((System.Windows.Threading.DispatcherTimer)Field(dock, "dismiss")).Interval.TotalMilliseconds;
                check(dock.Height == dock.ExpandedHeight && fullscreenWait > 1990 && fullscreenWait <= 2000,
                    "fullscreen aguarda dois segundos sem interação antes de recolher");
                dock.ApplyVisibility(true, false, true);
                var indicator = (Border)Field(dock, "hint");
                check(indicator.Width == 132 && indicator.Height == 5 && indicator.CornerRadius.TopLeft == 2.5 && indicator.Visibility == Visibility.Visible,
                    "indicador persistente 132x5 com cantos de 2,5");
                if (size == 36) Program.Capture(root, Math.Max(180, root.ActualWidth), 12, light ? "indicator-light.png" : "indicator-dark.png", false);
                indicator.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0) { RoutedEvent = System.Windows.Input.Mouse.MouseEnterEvent });
                check(dock.Height == dock.ExpandedHeight, "MouseEnter do indicador revela imediatamente sem aguardar timer");
                check(((SolidColorBrush)dock.Background).Color == Color.FromArgb(0, 0, 0, 0),
                    "janela raiz permanece estritamente transparente");
                check(surface.Effect == null && ((Grid)Field(dock, "capsuleLayer")).Clip is RectangleGeometry,
                    "pílula sem sombra externa e com clip arredondado único");
                check(((StackPanel)Field(dock, "bar")).Children.OfType<Button>().Any(b => (string)b.ToolTip == "Mostrar Área de Trabalho"),
                    "botão dedicado Mostrar Área de Trabalho presente na extremidade direita");
                check(dock.CapsuleHeight == size + 28 && dock.MaximumIconScale > 1, "pílula menor preserva magnificação contida");
                dock.Close();
            }
            UiTheme.Apply(false);
        }
        static void VerifyFullscreenPolicy(Action<bool, string> check)
        {
            var monitor = new Rect(-1920, 0, 1920, 1080);
            check(!Native.IsFullscreenBounds("Progman", monitor, monitor, false) && !Native.IsFullscreenBounds("WorkerW", monitor, monitor, false),
                "Progman e WorkerW nunca são classificados como fullscreen");
            check(!Native.IsFullscreenBounds("Chrome_WidgetWin_1", monitor, monitor, true), "janela maximizada com moldura permanece normal mesmo cobrindo o monitor");
            check(!Native.IsFullscreenBounds("App", new Rect(-1920, 0, 1920, 1040), monitor, false), "janela maximizada na área de trabalho útil não é fullscreen");
            check(Native.IsFullscreenBounds("Chrome_WidgetWin_1", monitor, monitor, false), "F11/borderless cobrindo todo o monitor é fullscreen, inclusive em coordenadas negativas");
            check(!Native.IsFullscreenBounds("App", new Rect(-1928, -8, 1936, 1096), monitor, false), "bordas invisíveis de janela maximizada não confundem fullscreen");
            check(EdgeMouseTrigger.Contains(new Rect(900, 1071, 132, 5), new Rect(0, 0, 1920, 1080), 950, 1079)
                && !EdgeMouseTrigger.Contains(new Rect(900, 1071, 132, 5), new Rect(0, 0, 1920, 1080), 20, 1079), "somente a região do LED e sua margem inferior revelam a doca");
            var trigger = EdgeMouseTrigger.ActivationBounds(new Rect(900, 1071, 132, 5), new Rect(0, 0, 1920, 1080));
            check(trigger.Width == 164 && trigger.Top == 1059 && trigger.Contains(890, 1062) && !trigger.Contains(870, 1040),
                "LED ganha tolerância pequena:16 para os lados e12 acima, sem exigir o limite da tela");
            var scaledTrigger = EdgeMouseTrigger.ActivationBounds(new Rect(1800, 2142, 264, 10), new Rect(0, 0, 3840, 2160));
            check(scaledTrigger.Width == 328 && scaledTrigger.Top == 2118, "tolerância do LED acompanha DPI de200%");
            check(Native.ClassifyDesktop("Progman", false) == true && Native.ClassifyDesktop("WorkerW", false) == true,
                "desktop reconhecido pela classe Win32");
            check(Native.ClassifyDesktop("Chrome_WidgetWin_1", false) == false && Native.ClassifyDesktop("CabinetWClass", false) == false,
                "aplicativos normais e fullscreen exigem LED ou Alt duplo");
            check(!Native.ClassifyDesktop("Aurora", true).HasValue && !Native.ClassifyDesktop("Shell_TrayWnd", false).HasValue,
                "menus próprios e bandeja preservam o contexto anterior");
            var placement = DockWindow.MoreMenuPlacement(new Size(260, 360), new Size(32, 64), new Point())[0].Point;
            check(placement.Y + 360 == 56 && placement.X + 260 == 32, "menu sobrepõe a doca, alinhado à direita e acima da borda inferior");
            check(DockWindow.AppTipTop(40, 30) + 30 <= 32, "nomes de aplicativos ficam acima da pílula com folga independente do menu");
            check(typeof(DockWindow).Assembly.GetType("AuroraDock.GlassBackdrop") == null && GlassMaterial.Create(false, .8) is LinearGradientBrush,
                "renderização usa somente material WPF sem HWND retangular de blur");
        }
        sealed class FakeVolume : IVolumeController
        {
            public double Level = 25; public bool Muted; public int Writes, Disposals;
            public void Read(out double volume, out bool muted) { volume = Level; muted = Muted; }
            public void SetVolume(double volume) { Level = volume; Writes++; }
            public void SetMuted(bool muted) { Muted = muted; Writes++; }
            public void Dispose() { Disposals++; }
        }
        static void VerifyDismissLoops(string directory, Action<bool, string> check)
        {
            var dock = new DockWindow(DockConfig.Defaults(), new ConfigStore(Path.Combine(directory, "dismiss-cycles")), true);
            dock.Settings = new SettingsWindow(dock); // An inactive settings window must not pin the dock.
            bool deadlinesKept = true, allCollapsed = true;
            var timer = (System.Windows.Threading.DispatcherTimer)Field(dock, "dismiss");
            var deadlineField = typeof(DockWindow).GetField("dismissAt", BindingFlags.Instance | BindingFlags.NonPublic);
            for (int cycle = 0; cycle < 100; cycle++)
            {
                bool fullscreen = cycle % 2 == 0;
                dock.ApplyVisibility(false, false, false);
                dock.ApplyVisibility(true, false, false, fullscreen);
                dock.ApplyVisibility(true, true, false, fullscreen);
                dock.ApplyVisibility(true, false, false, fullscreen);
                object deadline = deadlineField.GetValue(dock);
                for (int i = 0; i < 5; i++)
                {
                    timer.Stop(); dock.Reveal();
                    dock.ApplyVisibility(true, false, false, fullscreen);
                    deadlinesKept &= deadline != null && Object.Equals(deadline, deadlineField.GetValue(dock)) && timer.IsEnabled;
                }
                deadlineField.SetValue(dock, DateTime.UtcNow.AddMilliseconds(-1));
                // The periodic visibility check must enforce the deadline even if Timer.Tick was lost.
                timer.Stop(); dock.ApplyVisibility(true, false, false, fullscreen);
                allCollapsed &= dock.Height == 12;
            }
            check(deadlinesKept, "100 ciclos preservam prazo de recolhimento mesmo com reinícios do timer e Reveal repetido");
            check(allCollapsed, "100 ciclos recolhem com ajustes inativos e timer interrompido, inclusive em fullscreen");
            check(!VolumeFlyout.CaptureIsDragging(true, false) && VolumeFlyout.CaptureIsDragging(true, true),
                "captura antiga sem botão físico pressionado não bloqueia fechamento do volume");
            dock.Close();
        }
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd, int index);
        static void VerifyDockColors(string directory, Action<bool, string> check)
        {
            string hex;
            check(DockPalette.TryNormalize(" aBc123 ", out hex) && hex == "#ABC123", "HEX aceita seis dígitos com ou sem # e normaliza maiúsculas");
            check(!DockPalette.TryNormalize("#XYZ123", out hex) && !DockPalette.TryNormalize("#12345", out hex), "HEX inválido é recusado");
            var config = DockConfig.Defaults(); config.DockColor = "#a1b2c3";
            var store = new ConfigStore(Path.Combine(directory, "dock-colors")); store.Save(config);
            check(store.Load().DockColor == "#A1B2C3", "cor personalizada persiste no XML");
            config.DockColor = "inválido"; config.Normalize(); check(config.DockColor == "", "configuração inválida retorna ao material do tema");
            var dock = new DockWindow(config, store, true);
            new System.Windows.Interop.WindowInteropHelper(dock).EnsureHandle();
            var settings = new SettingsWindow(dock);
            IntPtr hwnd = new System.Windows.Interop.WindowInteropHelper(settings).EnsureHandle();
            int style = GetWindowLong(hwnd, -20);
            check(!settings.ShowInTaskbar && (style & 0x80) != 0 && (style & 0x40000) == 0 && (style & 0x08000000) == 0,
                "personalização é utilitário fora da taskbar e continua permitindo foco e digitação");
            check(Native.ClassifyDesktop("HwndWrapper", true, false) == false && !Native.ClassifyDesktop("HwndWrapper", true, true).HasValue,
                "personalização conta como aplicativo e não impede ocultação da doca");
            var enabled = (CheckBox)Field(settings, "customDockColor"); var input = (TextBox)Field(settings, "dockHex");
            enabled.IsChecked = true; input.Text = "#2458A6";
            check(settings.Apply() && store.Load().DockColor == "#2458A6", "aplicar cor HEX atualiza a doca e salva a escolha");
            var material = (LinearGradientBrush)((Border)Field(dock, "surface")).Background;
            check(material.GradientStops[0].Color.R == 0x24 && material.GradientStops[0].Color.G == 0x58 && material.GradientStops[0].Color.B == 0xA6,
                "gradiente usa a cor escolhida preservando transparência e contorno");
            Program.Capture((FrameworkElement)dock.Content, 1160, dock.ExpandedHeight, "dock-custom-blue.png", true);
            input.Text = "#ZZZZZZ";
            check(!settings.Apply() && dock.Config.DockColor == "#2458A6", "HEX inválido não altera preferências existentes");
            input.Text = "#E2E8F0"; settings.Apply();
            check(((SolidColorBrush)UiTheme.Get("BrushDockTextPrimary")).Color.R < 50, "cor clara usa texto escuro mesmo no tema escuro");
            Program.Capture((FrameworkElement)dock.Content, 1160, dock.ExpandedHeight, "dock-custom-light.png", true);
            Program.Capture((FrameworkElement)settings.Content, 980, 692, "settings-colors.png", false);
            enabled.IsChecked = false;
            check(settings.Apply() && store.Load().DockColor == "", "seguir tema remove a cor personalizada com persistência");
            settings.Close(); dock.Close(); UiTheme.SetGlassColor(null); UiTheme.Apply(false);
        }
        static void VerifyVolume(Action<bool, string> check)
        {
            var fake = new FakeVolume();
            var flyout = new VolumeFlyout(new Button(), delegate { }, delegate { return fake; });
            flyout.Refresh();
            check(flyout.Slider.Value == 25 && fake.Writes == 0, "volume inicial é lido sem modificar o áudio");
            flyout.Slider.Value = 42;
            check(fake.Level == 42 && fake.Writes == 1, "slider escreve volume no controlador geral");
            fake.Level = 78; fake.Muted = true; flyout.Refresh();
            check(flyout.Slider.Value == 78 && fake.Writes == 1 && flyout.MuteButton.Content.ToString() == "Ativar som", "alterações externas de volume e mute atualizam o popup sem loop de escrita");
            flyout.MuteButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check(!fake.Muted && fake.Writes == 2, "botão do popup alterna mute geral");
            check(flyout.Slider.Orientation == Orientation.Vertical && ((Popup)Field(flyout, "popup")).StaysOpen,
                "volume vertical abre por hover sem capturar o mouse do slider");
            var anchor = new Rect(100, 300, 32, 64); var popupBounds = new Rect(48, 20, 136, 272);
            check(VolumeFlyout.KeepOpen(anchor, popupBounds, new Point(116, 296), false)
                && !VolumeFlyout.KeepOpen(anchor, popupBounds, new Point(-100, -100), false), "corredor entre ícone e volume mantém hover e permite saída");
            check(VolumeFlyout.KeepOpen(anchor, popupBounds, new Point(-100, -100), true), "arrastar volume para fora do popup não fecha o regulador");
            flyout.View.Measure(new Size(136, Double.PositiveInfinity)); flyout.View.Arrange(new Rect(new Point(), flyout.View.DesiredSize)); flyout.View.UpdateLayout();
            var track = (Track)flyout.Slider.Template.FindName("PART_Track", flyout.Slider);
            flyout.Slider.Value = 25; flyout.View.UpdateLayout(); double low = track.Thumb.TranslatePoint(new Point(), flyout.Slider).Y;
            flyout.Slider.Value = 75; flyout.View.UpdateLayout(); double high = track.Thumb.TranslatePoint(new Point(), flyout.Slider).Y;
            check(track.Orientation == Orientation.Vertical && high < low, "template vertical move o thumb para cima quando o volume aumenta");
            foreach (bool light in new[] { false, true })
            {
                UiTheme.Apply(light);
                var preview = new VolumeFlyout(new Button(), delegate { }, delegate { return new FakeVolume(); }); preview.Refresh();
                preview.View.Measure(new Size(136, Double.PositiveInfinity));
                Program.Capture(preview.View, 136, Math.Ceiling(preview.View.DesiredSize.Height), light ? "volume-light.png" : "volume-dark.png", false);
                preview.Dispose();
            }
            UiTheme.Apply(false);
            flyout.Dispose(); flyout.Dispose(); check(fake.Disposals == 1, "controlador de volume é liberado uma única vez");
        }
        [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);
        [DllImport("user32.dll")] static extern int GetWindowRgn(IntPtr hwnd, IntPtr region);
        [DllImport("gdi32.dll")] static extern bool PtInRegion(IntPtr region, int x, int y);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr handle);
        static void VerifyNativeRegions(Action<bool, string> check)
        {
            var host = new Window { ShowInTaskbar = false, WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent };
            IntPtr hwnd = new System.Windows.Interop.WindowInteropHelper(host).EnsureHandle();
            foreach (double dpi in new[] { 1.0, 1.25, 1.5, 2.0 })
            {
                var rect = new Rect(12 * dpi, 30 * dpi, 300 * dpi, 74 * dpi);
                bool applied = Native.SetRoundedRegion(hwnd, rect, 20 * dpi, 20 * dpi);
                IntPtr copy = CreateRectRgn(0, 0, 0, 0);
                try
                {
                    bool copied = GetWindowRgn(hwnd, copy) > 0;
                    check(applied && copied && !PtInRegion(copy, (int)Math.Round(rect.Left), (int)Math.Round(rect.Top))
                        && !PtInRegion(copy, (int)Math.Round(rect.Right - 1), (int)Math.Round(rect.Bottom - 1))
                        && PtInRegion(copy, (int)Math.Round(rect.Left + rect.Width / 2), (int)Math.Round(rect.Top + rect.Height / 2)),
                        "região HWND real exclui cantos e mantém centro em DPI " + (dpi * 100) + "%");
                }
                finally { DeleteObject(copy); }
            }
            host.Close();
        }
        static void RenderControls(string directory, bool light)
        {
            var panel = new StackPanel { Width = 440, Margin = new Thickness(20) };
            var frame = new Border { Child = panel }; UiTheme.Use(frame, Border.BackgroundProperty, "BrushSurfacePrimary");
            panel.Children.Add(new Label { Content = "Contraste de controles · " + (light ? "claro" : "escuro") });
            panel.Children.Add(new CheckBox { Content = "Selecionado", IsChecked = true });
            panel.Children.Add(new RadioButton { Content = "Opção selecionada", IsChecked = true });
            panel.Children.Add(new TextBox { Text = "Texto editável 0123456789", Margin = new Thickness(0, 6, 0, 6) });
            panel.Children.Add(new TextBox { Tag = "Placeholder legível", Margin = new Thickness(0, 6, 0, 6) });
            panel.Children.Add(new Slider { Minimum = 0, Maximum = 100, Value = 65 });
            panel.Children.Add(new Button { Content = "Aplicar alterações", Style = (Style)Application.Current.FindResource("AccentButton"), Margin = new Thickness(0, 6, 0, 6) });
            panel.Children.Add(new Button { Content = "Desabilitado", IsEnabled = false });
            var combo = new ComboBox { ItemsSource = new[] { "Vidro fumê", "Cores vivas" }, SelectedIndex = 1, Margin = new Thickness(0, 6, 0, 6) }; panel.Children.Add(combo);
            var menu = new ContextMenu(); menu.Items.Add(new MenuItem { Header = "Configurações..." }); menu.Items.Add(new MenuItem { Header = "Doca ativa", IsCheckable = true, IsChecked = true }); menu.Items.Add(new MenuItem { Header = "Indisponível", IsEnabled = false });
            // Render the exact popup templates as independent visuals without exposing windows or changing the shell.
            Program.Capture(menu, 440, 140, light ? "menu-light.png" : "menu-dark.png", false);
            Program.Capture(new ToolTip { Content = "Tooltip legível 25:00" }, 240, 45, light ? "tooltip-light.png" : "tooltip-dark.png", false);
            Program.Capture(frame, 480, 640, light ? "controls-light.png" : "controls-dark.png", false);
            combo.ApplyTemplate(); var popup = (Popup)combo.Template.FindName("PART_Popup", combo);
            var popupChild = (FrameworkElement)popup.Child;
            Program.Capture(popupChild, 440, 130, light ? "dropdown-light.png" : "dropdown-dark.png", false);
        }
    }
}


