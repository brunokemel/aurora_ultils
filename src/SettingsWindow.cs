using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using Forms = System.Windows.Forms;

namespace AuroraDock
{
    /// <summary>Editor das preferências e atalhos; Apply valida os campos antes de persistir alterações.</summary>
    public class SettingsWindow : Window
    {
        readonly DockWindow dock;
        readonly List<Button> navigation = new List<Button>();
        readonly List<FrameworkElement> pages = new List<FrameworkElement>();
        readonly List<Button> profileButtons = new List<Button>();
        Grid pageHost;
        TextBlock heading, description, status, sizeLabel, opacityLabel;
        Slider size, opacity, minutes;
        CheckBox active, vivid, light, magnify, autoHide, minimal, replace, clock, focus, battery, running, startup;
        TextBox profileName;
        TextBox dockHex;
        CheckBox customDockColor;
        Border dockColorPreview;
        TextBlock dockColorMessage;
        ListBox appList;
        string accent;
        Brush muted { get { return UiTheme.Get("BrushTextMuted"); } }
        Brush accentBrush { get { return UiTheme.Get("BrushAccent"); } }
        DockProfile Profile { get { return dock.Config.Profiles[dock.Config.ActiveProfile]; } }

        public SettingsWindow(DockWindow owner)
        {
            dock = owner; Title = "Aurora Dock · Personalização"; Width = 980; Height = 730;
            ShowInTaskbar = false;
            SourceInitialized += delegate { Native.HideFromTaskbar(new WindowInteropHelper(this).Handle); };
            MinWidth = 790; MinHeight = 590; WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = UiTheme.Get("BrushSurfacePrimary"); Foreground = UiTheme.Get("BrushTextPrimary"); FontFamily = new FontFamily("Segoe UI");
            UiTheme.Use(this, Control.BackgroundProperty, "BrushSurfacePrimary"); UiTheme.Use(this, Control.ForegroundProperty, "BrushTextPrimary");
            var area = SystemParameters.WorkArea; Width = Math.Min(Width, area.Width - 24); Height = Math.Min(Height, area.Height - 24);
            MinHeight = Math.Min(MinHeight, Height); MinWidth = Math.Min(MinWidth, Width);
            var root = new Grid { Background = Background, UseLayoutRounding = true }; root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(204) }); root.ColumnDefinitions.Add(new ColumnDefinition());
            var side = new Grid { Background = UiTheme.Get("BrushSurfaceCard") };
            side.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); side.RowDefinitions.Add(new RowDefinition()); side.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var brand = new StackPanel { Margin = new Thickness(24, 32, 16, 32) };
            var mark = new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(14), Background = accentBrush, HorizontalAlignment = HorizontalAlignment.Left, Child = new TextBlock { Text = "a", FontSize = 34, FontWeight = FontWeights.SemiBold, Foreground = UiTheme.Get("BrushTextOnAccent"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, -5, 0, 0) } };
            brand.Children.Add(mark); brand.Children.Add(Text("aurora", 27, true, new Thickness(0, 11, 0, 0)));
            brand.Children.Add(Text("UM LUGAR PARA SEU RITMO", 8, false, new Thickness(0, 5, 0, 0))); side.Children.Add(brand);
            var nav = new StackPanel { Margin = new Thickness(12, 0, 12, 0) }; Grid.SetRow(nav, 1); side.Children.Add(nav);
            string[] labels = { "Aparência", "Aplicativos", "Widgets", "Sistema" };
            string[] glyphs = { "\uE790", "\uE71D", "\uE80A", "\uE713" };
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                var content = new StackPanel { Orientation = Orientation.Horizontal, Width = 142 };
                content.Children.Add(new TextBlock { Text = glyphs[i], FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 17, VerticalAlignment = VerticalAlignment.Center, Foreground = accentBrush, Margin = new Thickness(0, 0, 13, 0) });
                content.Children.Add(Text(labels[i], 13, false, new Thickness(0)));
                var button = new Button { Content = content, Height = 45, Margin = new Thickness(0, 3, 0, 3), BorderThickness = new Thickness(0), Background = UiTheme.Get("BrushTransparent") };
                button.Click += delegate { SelectPage(index); }; navigation.Add(button); nav.Children.Add(button);
            }
            var sideFooter = new StackPanel { Margin = new Thickness(24, 12, 18, 25) }; Grid.SetRow(sideFooter, 2);
            sideFooter.Children.Add(Text("FEITO PARA WINDOWS", 9, true, new Thickness(0)));
            sideFooter.Children.Add(Text("Nativo. Leve. Seu.", 12, false, new Thickness(0, 7, 0, 0)));
            sideFooter.Children.Add(Text("v" + typeof(SettingsWindow).Assembly.GetName().Version.ToString(3), 10, false, new Thickness(0, 12, 0, 0))); side.Children.Add(sideFooter); root.Children.Add(side);
            var main = new Grid { Margin = new Thickness(32, 28, 32, 20) }; Grid.SetColumn(main, 1);
            main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            main.RowDefinitions.Add(new RowDefinition()); main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var header = new StackPanel();
            active = Check("Doca Ativa: " + (dock.DockActive ? "Ligado" : "Desligado"), dock.DockActive); active.Style = (Style)FindResource("DockSwitch");
            active.Checked += delegate { dock.SetDockActive(true); }; active.Unchecked += delegate { dock.SetDockActive(false); };
            header.Children.Add(active); header.Children.Add(Text("SEU ESPAÇO. SEU RITMO.", 10, true, new Thickness(0, 0, 0, 7)));
            heading = Text("", 28, true, new Thickness(0)); description = Text("", 13, false, new Thickness(0, 9, 0, 0)); description.TextWrapping = TextWrapping.Wrap;
            header.Children.Add(heading); header.Children.Add(description); main.Children.Add(header);
            var profiles = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 22, 0, 20) }; Grid.SetRow(profiles, 1);
            for (int i = 0; i < dock.Config.Profiles.Count; i++)
            {
                int index = i; var button = new Button { Content = dock.Config.Profiles[i].Name, Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(15, 8, 15, 8) };
                button.Click += delegate { dock.SetProfile(index); }; profileButtons.Add(button); profiles.Children.Add(button);
            }
            var profileScroll = new ScrollViewer { Content = profiles, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
            Grid.SetRow(profileScroll, 1); main.Children.Add(profileScroll);
            pageHost = new Grid(); Grid.SetRow(pageHost, 2); main.Children.Add(pageHost);
            pages.Add(Appearance()); pages.Add(Apps()); pages.Add(Widgets()); pages.Add(SystemPage());
            foreach (FrameworkElement page in pages)
            {
                var scroll = new ScrollViewer { Content = page, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 0, 10, 4), Visibility = Visibility.Collapsed };
                pageHost.Children.Add(scroll);
            }
            var footer = new Grid { Margin = new Thickness(0, 16, 0, 0) }; footer.ColumnDefinitions.Add(new ColumnDefinition()); footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            status = Text("Alterações de aparência e widgets precisam ser aplicadas.", 11, false, new Thickness(0, 0, 16, 0)); status.TextWrapping = TextWrapping.Wrap; status.VerticalAlignment = VerticalAlignment.Center; footer.Children.Add(status);
            var apply = new Button { Content = "Aplicar alterações", Style = (Style)FindResource("AccentButton"), BorderThickness = new Thickness(0), Padding = new Thickness(22, 12, 22, 12) };
            apply.Click += delegate { Apply(); }; Grid.SetColumn(apply, 1); footer.Children.Add(apply); Grid.SetRow(footer, 3); main.Children.Add(footer);
            root.Children.Add(main); Content = root; RefreshApps(); SelectPage(0); UiTheme.BindTree(root);
        }

        TextBlock Text(string text, double size, bool bold, Thickness margin)
        { return new TextBlock { Text = text, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Foreground = bold ? UiTheme.Get("BrushTextPrimary") : muted, Margin = margin, TextWrapping = TextWrapping.Wrap }; }
        StackPanel Section(string title, string subtitle)
        {
            var panel = new StackPanel(); panel.Children.Add(Text(title, 17, true, new Thickness(0, 0, 0, 7)));
            panel.Children.Add(Text(subtitle, 12, false, new Thickness(0, 0, 0, 16))); return panel;
        }
        Border Card(UIElement child)
        { return new Border { Background = UiTheme.Get("BrushSurfaceCard"), BorderBrush = UiTheme.Get("BrushBorderSubtle"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(20), Margin = new Thickness(0, 0, 0, 14), Child = child }; }
        CheckBox Check(string title, bool value)
        { return new CheckBox { Content = title, IsChecked = value }; }
        Slider Slider(double min, double max, double value, double step)
        { return new Slider { Minimum = min, Maximum = max, Value = value, TickFrequency = step, IsSnapToTickEnabled = true, Margin = new Thickness(0, 9, 0, 14) }; }

        FrameworkElement Appearance()
        {
            var page = new StackPanel();
            var preview = new Grid { Height = 92 };
            preview.ColumnDefinitions.Add(new ColumnDefinition()); preview.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var copy = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            copy.Children.Add(Text("Um dock para cada momento.", 18, true, new Thickness(0, 0, 18, 7)));
            copy.Children.Add(Text("Troque de ambiente com a roda do mouse.\nPasse pelos ícones e veja o dock ganhar vida.", 12, false, new Thickness(0, 0, 12, 0))); preview.Children.Add(copy);
            var mini = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            string[] symbols = { "\uE8B7", "\uE774", "\uE70B" }; string[] colors = { "#F7C968", "#63C9F1", "#C4B5FD" };
            for (int i = 0; i < 3; i++) mini.Children.Add(new Border { Width = i == 1 ? 45 : 34, Height = i == 1 ? 45 : 34, CornerRadius = new CornerRadius(10), Background = DockWindow.Brush(colors[i]), Margin = new Thickness(4), VerticalAlignment = VerticalAlignment.Bottom, Child = new TextBlock { Text = symbols[i], FontFamily = new FontFamily("Segoe MDL2 Assets"), Foreground = UiTheme.Get("BrushIconInk"), FontSize = 20, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } });
            Grid.SetColumn(mini, 1); preview.Children.Add(mini); page.Children.Add(Card(preview));
            var look = Section("Do seu jeito", "Ajustes visuais para todos os ambientes.");
            var sizeRow = new DockPanel(); sizeRow.Children.Add(Text("Tamanho dos ícones", 13, true, new Thickness(0))); sizeLabel = Text("", 12, false, new Thickness(16, 0, 0, 0)); sizeRow.Children.Add(sizeLabel); look.Children.Add(sizeRow);
            size = Slider(30, 58, dock.Config.IconSize, 2); sizeLabel.Text = ((int)size.Value) + " px";
            size.ValueChanged += delegate { sizeLabel.Text = ((int)size.Value) + " px"; }; look.Children.Add(size);
            var opacityRow = new DockPanel(); opacityRow.Children.Add(Text("Opacidade do vidro", 13, true, new Thickness(0))); opacityLabel = Text("", 12, false, new Thickness(16, 0, 0, 0)); opacityRow.Children.Add(opacityLabel); look.Children.Add(opacityRow);
            opacity = Slider(45, 100, Math.Round(dock.Config.Opacity * 100), 1); opacityLabel.Text = ((int)opacity.Value) + "%";
            opacity.ValueChanged += delegate { opacityLabel.Text = ((int)opacity.Value) + "%"; }; look.Children.Add(opacity);
            light = Check("Usar tema claro", dock.Config.LightTheme);
            light.Checked += delegate { UiTheme.Apply(true); }; light.Unchecked += delegate { UiTheme.Apply(false); }; magnify = Check("Ampliar ícones próximos ao ponteiro", dock.Config.Magnify); autoHide = Check("Manter só o LED enquanto houver um aplicativo em uso", dock.Config.AutoHide);
            minimal = Check("Modo minimalista: widgets no menu e relógio discreto", dock.Config.MinimalMode);
            vivid = Check("Widgets com cores vivas (desmarque para vidro fumê)", dock.Config.VividWidgets);
            look.Children.Add(vivid); look.Children.Add(minimal); look.Children.Add(light); look.Children.Add(magnify); look.Children.Add(autoHide); page.Children.Add(Card(look));
            page.Children.Insert(0, Card(DockColorSection()));
            var environment = Section("Seu ambiente", "Nome e cor do perfil selecionado.");
            profileName = new TextBox { MaxLength = 22 }; environment.Children.Add(profileName);
            var palette = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 16, 0, 0) };
            foreach (string color in new[] { "#A3C7FF", "#C4B5FD", "#77DFB5", "#F7C968", "#F8B5CA", "#66D9E8" })
            {
                string captured = color; var swatch = new Button { Width = 32, Height = 32, Background = DockWindow.Brush(color), BorderThickness = new Thickness(2), BorderBrush = UiTheme.Get("BrushTransparent"), Margin = new Thickness(0, 0, 10, 0), Padding = new Thickness(0), ToolTip = color };
                swatch.Click += delegate
                {
                    accent = captured;
                    foreach (Button b in palette.Children) b.BorderBrush = b == swatch ? UiTheme.Get("BrushTextPrimary") : UiTheme.Get("BrushTransparent");
                }; palette.Children.Add(swatch);
            }
            environment.Children.Add(palette); page.Children.Add(Card(environment)); return page;
        }
        FrameworkElement DockColorSection()
        {
            var section = Section("Cor da doca", "Escolha uma sugestão, abra a paleta completa ou digite uma cor hexadecimal.");
            customDockColor = Check("Usar cor personalizada", !String.IsNullOrEmpty(dock.Config.DockColor)); section.Children.Add(customDockColor);
            dockColorPreview = new Border { Height = 42, CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), BorderBrush = UiTheme.Get("BrushGlassRim"), Margin = new Thickness(0, 4, 0, 10) };
            section.Children.Add(dockColorPreview);
            var suggestions = new WrapPanel();
            foreach (string color in DockPalette.Suggestions)
            {
                string captured = color;
                var swatch = new Button { Width = 30, Height = 30, Padding = new Thickness(0), Margin = new Thickness(0, 0, 8, 8), ToolTip = color,
                    Content = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(6), Background = DockWindow.Brush(color) } };
                swatch.Click += delegate { customDockColor.IsChecked = true; dockHex.Text = captured; }; suggestions.Children.Add(swatch);
            }
            section.Children.Add(suggestions);
            var controls = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            controls.Children.Add(Text("HEX", 12, true, new Thickness(0, 10, 10, 0)));
            dockHex = new TextBox { Text = String.IsNullOrEmpty(dock.Config.DockColor) ? "#202832" : dock.Config.DockColor, Width = 120, MaxLength = 7, Margin = new Thickness(0, 0, 10, 6) };
            System.Windows.Automation.AutomationProperties.SetName(dockHex, "Cor hexadecimal da doca");
            controls.Children.Add(dockHex);
            var fullPalette = new Button { Content = "Paleta completa…", Margin = new Thickness(0, 0, 10, 6) };
            fullPalette.Click += delegate { PickDockColor(); }; controls.Children.Add(fullPalette);
            var reset = new Button { Content = "Seguir tema", Margin = new Thickness(0, 0, 0, 6) }; reset.Click += delegate { customDockColor.IsChecked = false; }; controls.Children.Add(reset);
            section.Children.Add(controls);
            dockColorMessage = Text("", 11, false, new Thickness(0, 4, 0, 0)); section.Children.Add(dockColorMessage);
            dockHex.TextChanged += delegate { if (dockHex.IsKeyboardFocusWithin) customDockColor.IsChecked = true; UpdateDockColorPreview(); };
            customDockColor.Checked += delegate { UpdateDockColorPreview(); }; customDockColor.Unchecked += delegate { UpdateDockColorPreview(); };
            opacity.ValueChanged += delegate { UpdateDockColorPreview(); };
            light.Checked += delegate { UpdateDockColorPreview(); }; light.Unchecked += delegate { UpdateDockColorPreview(); };
            UpdateDockColorPreview(); return section;
        }
        void UpdateDockColorPreview()
        {
            if (dockHex == null || dockColorMessage == null) return;
            string color; bool valid = DockPalette.TryNormalize(dockHex.Text, out color);
            dockColorMessage.Text = customDockColor.IsChecked != true ? "Acompanha o tema claro ou escuro." : valid ? color + " · clique em Aplicar alterações para salvar." : "Use seis dígitos: #RRGGBB. Exemplo: #2458A6.";
            dockColorPreview.Background = GlassMaterial.Create(light.IsChecked == true, opacity.Value / 100, customDockColor.IsChecked == true && valid ? color : null);
        }
        sealed class DialogOwner : Forms.IWin32Window
        {
            public IntPtr Handle { get; private set; }
            public DialogOwner(IntPtr handle) { Handle = handle; }
        }
        void PickDockColor()
        {
            string hex; DockPalette.TryNormalize(dockHex.Text, out hex);
            using (var dialog = new Forms.ColorDialog { FullOpen = true, AnyColor = true, AllowFullOpen = true })
            {
                string valid; if (DockPalette.TryNormalize(hex, out valid)) dialog.Color = System.Drawing.ColorTranslator.FromHtml(valid);
                if (dialog.ShowDialog(new DialogOwner(new WindowInteropHelper(this).EnsureHandle())) != Forms.DialogResult.OK) return;
                customDockColor.IsChecked = true;
                dockHex.Text = "#" + dialog.Color.R.ToString("X2") + dialog.Color.G.ToString("X2") + dialog.Color.B.ToString("X2");
            }
        }

        FrameworkElement Apps()
        {
            var page = new StackPanel();
            var intro = Section("Os aplicativos certos, na hora certa", "Cada ambiente tem seus próprios atalhos. Arraste arquivos ou pastas para o dock para adicionar.");
            var buttons = new WrapPanel(); var add = new Button { Content = "+ Adicionar aplicativo", Margin = new Thickness(0, 0, 8, 8) };
            add.Click += delegate { dock.PickApps(); }; buttons.Children.Add(add);
            var folder = new Button { Content = "Adicionar pasta", Margin = new Thickness(0, 0, 8, 8) };
            folder.Click += delegate
            {
                using (var picker = new System.Windows.Forms.FolderBrowserDialog { Description = "Escolha a pasta para fixar no dock" })
                { if (picker.ShowDialog() == System.Windows.Forms.DialogResult.OK) dock.AddPaths(new[] { picker.SelectedPath }); }
            }; buttons.Children.Add(folder); intro.Children.Add(buttons); page.Children.Add(Card(intro));
            appList = new ListBox { Height = 190, Margin = new Thickness(0, 0, 0, 12) }; page.Children.Add(appList);
            var actions = new WrapPanel();
            var left = new Button { Content = "Mover para cima", Margin = new Thickness(0, 0, 8, 8) }; left.Click += delegate { MoveSelected(-1); }; actions.Children.Add(left);
            var right = new Button { Content = "Mover para baixo", Margin = new Thickness(0, 0, 8, 8) }; right.Click += delegate { MoveSelected(1); }; actions.Children.Add(right);
            var remove = new Button { Content = "Remover", Margin = new Thickness(0, 0, 8, 8) };
            remove.Click += delegate
            { var app = SelectedApp(); if (app == null) return; Profile.Apps.Remove(app); dock.Save(); dock.Build(); RefreshApps(); };
            actions.Children.Add(remove); page.Children.Add(actions);
            page.Children.Add(Text("A lista é salva imediatamente. Clique com o botão direito nos ícones para mais opções.\nCtrl + roda do mouse percorre a lista do dock. Botão do meio abre uma nova janela.", 12, false, new Thickness(0, 8, 0, 0)));
            return page;
        }
        DockApp SelectedApp() { var row = appList.SelectedItem as ListBoxItem; return row == null ? null : row.Tag as DockApp; }
        void MoveSelected(int direction)
        {
            DockApp app = SelectedApp(); if (app == null) return;
            dock.MoveApp(app, direction);
            foreach (ListBoxItem row in appList.Items) if (row.Tag == app) { appList.SelectedItem = row; appList.ScrollIntoView(row); break; }
        }

        FrameworkElement Widgets()
        {
            var page = new StackPanel(); var widgets = Section("Informação, sem sair do fluxo", "No modo minimalista, foco e energia ficam no menu de três pontos.");
            clock = Check("Relógio e data", dock.Config.ShowClock); focus = Check("Pomodoro com iniciar, pausar e reiniciar", dock.Config.ShowPomodoro); battery = Check("Bateria e alimentação", dock.Config.ShowBattery);
            widgets.Children.Add(clock); widgets.Children.Add(focus); widgets.Children.Add(battery); page.Children.Add(Card(widgets));
            var timer = Section("Tempo de foco", "O cronômetro continua contando ao trocar de ambiente.");
            var timeLabel = Text(dock.Config.FocusMinutes + " minutos por sessão", 14, true, new Thickness(0)); timer.Children.Add(timeLabel);
            minutes = Slider(1, 120, dock.Config.FocusMinutes, 1); minutes.ValueChanged += delegate { timeLabel.Text = (int)minutes.Value + " minutos por sessão"; }; timer.Children.Add(minutes);
            timer.Children.Add(Text("Alterar a duração reinicia o cronômetro. Ao terminar, o Aurora avisa pela bandeja e emite um som.", 12, false, new Thickness(0))); page.Children.Add(Card(timer));
            return page;
        }

        FrameworkElement SystemPage()
        {
            var page = new StackPanel(); var behavior = Section("Pronto quando você estiver", "Preferências deste usuário do Windows.");
            startup = Check("Iniciar Aurora Dock ao entrar no Windows", dock.Config.StartWithWindows);
            replace = Check("Substituir a barra principal enquanto o Aurora estiver aberto", dock.Config.ReplaceTaskbar);
            running = Check("Exibir aplicativos com janelas abertas", dock.Config.ShowRunning); behavior.Children.Add(replace); behavior.Children.Add(startup); behavior.Children.Add(running); page.Children.Add(Card(behavior));
            var shortcuts = Section("Sempre por perto", "Iniciar, busca, notificações e controles rápidos usam o Windows.");
            shortcuts.Children.Add(Text("Alt duas vezes   ·   mostrar ou recolher a doca\nCtrl + Alt + D   ·   ativar ou pausar a doca\nRoda do mouse   ·   trocar de ambiente\nCtrl + roda do mouse   ·   percorrer ícones\nBandeja do sistema   ·   personalizar ou sair", 13, false, new Thickness(0)));
            shortcuts.Children.Add(Text("A barra principal é restaurada ao sair. Com ocultação automática, o Aurora não reserva espaço. A personalização não impede o recolhimento da doca. Pelo menu de três pontos, revele a bandeja original por 15 segundos.", 12, false, new Thickness(0, 18, 0, 0)));
            var restore = new Button { Content = "Restaurar barra original agora", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 14, 0, 0) };
            restore.Click += delegate { replace.IsChecked = false; dock.RestoreOriginal(); status.Text = "Barra original restaurada."; }; shortcuts.Children.Add(restore); page.Children.Add(Card(shortcuts));
            var data = Section("Suas preferências ficam aqui", "Sem conta, sem telemetria e sem serviços em segundo plano.");
            data.Children.Add(Text(dock.Store.DirectoryPath, 11, false, new Thickness(0, 0, 0, 12)));
            var open = new Button { Content = "Abrir pasta das configurações", HorizontalAlignment = HorizontalAlignment.Left };
            open.Click += delegate { dock.Launch(dock.Store.DirectoryPath); }; data.Children.Add(open); page.Children.Add(Card(data));
            var quit = new Button { Content = "Encerrar Aurora Dock", HorizontalAlignment = HorizontalAlignment.Left }; quit.Click += delegate { dock.Close(); }; page.Children.Add(quit);
            return page;
        }

        internal void SelectPage(int index)
        {
            string[] titles = { "Personalize seu dock", "Seu dock, seus aplicativos", "Pequenos widgets. Mais foco.", "Em sintonia com o Windows" };
            string[] descriptions = { "Vidro, cores e movimento para um desktop com a sua cara.", "Organize os atalhos de cada momento do seu dia.", "O essencial à vista, sem abrir mais uma janela.", "Controle como o Aurora se comporta no seu computador." };
            heading.Text = titles[index]; description.Text = descriptions[index];
            for (int i = 0; i < navigation.Count; i++)
            {
                UiTheme.Use(navigation[i], Control.BackgroundProperty, i == index ? "BrushSurfaceHover" : "BrushTransparent");
                ((UIElement)pageHost.Children[i]).Visibility = i == index ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        public void RefreshApps()
        {
            if (appList == null) return;
            appList.Items.Clear();
            foreach (DockApp app in Profile.Apps)
            {
                var row = new Grid(); row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) }); row.ColumnDefinitions.Add(new ColumnDefinition());
                ImageSource icon = Native.IconFor(app.Target);
                if (icon != null) row.Children.Add(new Image { Source = icon, Width = 25, Height = 25, HorizontalAlignment = HorizontalAlignment.Left });
                else row.Children.Add(new TextBlock { Text = app.Glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), Foreground = DockWindow.Brush(app.Color), FontSize = 23, VerticalAlignment = VerticalAlignment.Center });
                var label = new StackPanel(); label.Children.Add(Text(app.Name, 13, true, new Thickness(0)));
                label.Children.Add(new TextBlock { Text = app.Target, FontSize = 10, Foreground = muted, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) });
                Grid.SetColumn(label, 1); row.Children.Add(label); appList.Items.Add(new ListBoxItem { Content = row, Tag = app });
            }
            for (int i = 0; i < profileButtons.Count; i++)
            {
                profileButtons[i].Content = dock.Config.Profiles[i].Name;
                profileButtons[i].Background = i == dock.Config.ActiveProfile ? UiTheme.Get("BrushSurfaceHover") : UiTheme.Get("BrushTransparent");
                profileButtons[i].BorderBrush = i == dock.Config.ActiveProfile ? DockWindow.Brush(Profile.Accent) : UiTheme.Get("BrushBorderSubtle");
            }
            profileName.Text = Profile.Name; accent = Profile.Accent; UiTheme.BindTree((DependencyObject)Content);
        }

        internal void UpdateActiveState()
        {
            if (active == null) return;
            active.Content = "Doca Ativa: " + (dock.DockActive ? "Ligado" : "Desligado");
            if (active.IsChecked != dock.DockActive) active.IsChecked = dock.DockActive;
        }

        /// <summary>Valida a entrada, atualiza a doca e persiste preferências; retorna false quando a aplicação falha.</summary>
        public bool Apply()
        {
            string selectedColor = "";
            if (customDockColor.IsChecked == true && !DockPalette.TryNormalize(dockHex.Text, out selectedColor))
            { status.Text = "Cor inválida. Use #RRGGBB, por exemplo #2458A6."; return false; }
            bool enableStartup = startup.IsChecked == true;
            if (!dock.IsPreview)
            {
                try { Startup.Set(enableStartup); }
                catch (Exception e)
                {
                    if (!(e is UnauthorizedAccessException) && !(e is System.Security.SecurityException) && !(e is IOException)) throw;
                    status.Text = "O Windows impediu a alteração da inicialização. " + e.Message; return false;
                }
            }
            var config = dock.Config; config.IconSize = (int)size.Value; config.Opacity = opacity.Value / 100;
            config.DockColor = customDockColor.IsChecked == true ? selectedColor : "";
            config.LightTheme = light.IsChecked == true; config.Magnify = magnify.IsChecked == true; config.AutoHide = autoHide.IsChecked == true;
            config.VividWidgets = vivid.IsChecked == true; config.MinimalMode = minimal.IsChecked == true; config.ReplaceTaskbar = replace.IsChecked == true;
            config.ShowClock = clock.IsChecked == true; config.ShowPomodoro = focus.IsChecked == true; config.ShowBattery = battery.IsChecked == true;
            config.ShowRunning = running.IsChecked == true; config.StartWithWindows = enableStartup;
            if ((int)minutes.Value != config.FocusMinutes) { config.FocusMinutes = (int)minutes.Value; dock.Pomodoro.Reset(config.FocusMinutes); }
            if (!String.IsNullOrWhiteSpace(profileName.Text)) Profile.Name = profileName.Text.Trim();
            Profile.Accent = accent;
            bool saved = dock.Save(); dock.Build(); RefreshApps();
            status.Text = saved ? "Preferências aplicadas. Seu dock já está atualizado." : "Aplicado nesta sessão. Não foi possível salvar para a próxima abertura.";
            return saved;
        }
    }
}
