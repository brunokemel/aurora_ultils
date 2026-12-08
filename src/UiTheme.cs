using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AuroraDock
{
    internal static class UiTheme
    {
        static double glassOpacity = .88;
        static string glassColor;
        public static void SetGlassOpacity(double opacity) { glassOpacity = opacity; }
        public static void SetGlassColor(string color) { glassColor = color; }
        static readonly string[] Keys = { "BrushSurfacePrimary", "BrushSurfaceCard", "BrushSurfaceInput", "BrushSurfaceHover", "BrushSurfacePressed", "BrushTextPrimary", "BrushTextSecondary", "BrushTextMuted", "BrushBorderSubtle", "BrushAccent", "BrushTextOnAccent", "BrushTransparent", "BrushIconInk", "BrushDockTextPrimary", "BrushDockTextSecondary" };
        public static Brush Get(string key) { return (Brush)Application.Current.FindResource(key); }
        public static void Use(FrameworkElement element, DependencyProperty property, string key) { element.SetResourceReference(property, key); }
        public static void Apply(bool light)
        {
            string[] names = { "SurfacePrimary", "SurfaceCard", "SurfaceInput", "SurfaceHover", "SurfacePressed", "TextPrimary", "TextSecondary", "TextMuted", "BorderSubtle", "Accent", "TextOnAccent", "GlassFallback", "GlassTint", "Divider", "DockHover", "DockPressed", "DockRing" };
            foreach (string name in names)
            {
                if (name == "GlassFallback") { Application.Current.Resources["BrushGlassFallback"] = GlassMaterial.Create(light, glassOpacity, glassColor); continue; }
                var color = (Color)Application.Current.FindResource("Color" + name + (light ? "Light" : "Dark"));
                var brush = new SolidColorBrush(color); brush.Freeze(); Application.Current.Resources["Brush" + name] = brush;
            }
            bool dockLight = DockPalette.LightBackground(glassColor, light);
            Application.Current.Resources["BrushDockTextPrimary"] = new SolidColorBrush(dockLight ? Color.FromRgb(20, 32, 51) : Color.FromRgb(244, 247, 252));
            Application.Current.Resources["BrushDockTextSecondary"] = new SolidColorBrush(dockLight ? Color.FromRgb(51, 68, 91) : Color.FromRgb(195, 205, 220));
            foreach (string name in new[] { "DockHover", "DockPressed", "DockRing" })
                Application.Current.Resources["Brush" + name] = new SolidColorBrush((Color)Application.Current.FindResource("Color" + name + (dockLight ? "Light" : "Dark")));
        }
        // Convert semantic brushes assigned by code into live resource references, including detached popup trees.
        public static void BindTree(DependencyObject node) { BindTree(node, new HashSet<DependencyObject>()); }
        static void BindTree(DependencyObject node, HashSet<DependencyObject> visited)
        {
            if (!visited.Add(node)) return;
            var element = node as FrameworkElement;
            if (element != null)
            {
                var properties = new[] { Control.ForegroundProperty, Control.BackgroundProperty, Control.BorderBrushProperty,
                    TextBlock.ForegroundProperty, Border.BackgroundProperty, Border.BorderBrushProperty, Panel.BackgroundProperty };
                foreach (var property in properties)
                {
                    var value = element.ReadLocalValue(property) as Brush;
                    if (value == null) continue;
                    foreach (string key in Keys) if (Object.ReferenceEquals(value, Get(key))) { Use(element, property, key); break; }
                }
            }
            // Content controls may not have generated their visual templates yet.
            // Walk logical children too, so collapsed pages receive live resource references.
            foreach (object child in LogicalTreeHelper.GetChildren(node))
            { var dependency = child as DependencyObject; if (dependency != null) BindTree(dependency, visited); }
            if (node is Visual)
                for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++) BindTree(VisualTreeHelper.GetChild(node, i), visited);
        }
    }
}
