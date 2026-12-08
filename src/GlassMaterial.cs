using System;
using System.Windows;
using System.Windows.Media;

namespace AuroraDock
{
    // A single per-pixel WPF material avoids the rectangular native backdrop entirely.
    // This is translucent glass styling, without a separate blur HWND.
    internal static class GlassMaterial
    {
        internal static Brush Create(bool light, double opacity, string hex = null)
        {
            byte alpha = (byte)Math.Round(255 * Math.Max(.45, Math.Min(1, opacity)));
            var top = light ? Color.FromArgb(alpha, 239, 243, 249) : Color.FromArgb(alpha, 34, 40, 50);
            var bottom = light ? Color.FromArgb((byte)(alpha * .94), 218, 226, 238) : Color.FromArgb((byte)(alpha * .94), 17, 22, 30);
            string normalized;
            if (DockPalette.TryNormalize(hex, out normalized))
            {
                var color = (Color)ColorConverter.ConvertFromString(normalized);
                top = Color.FromArgb(alpha, color.R, color.G, color.B);
                bottom = Color.FromArgb((byte)(alpha * .94), (byte)(color.R * .85), (byte)(color.G * .85), (byte)(color.B * .85));
            }
            var material = new LinearGradientBrush(top, bottom, new Point(0, 0), new Point(0, 1));
            material.Freeze(); return material;
        }
    }
    internal static class DockPalette
    {
        internal static readonly string[] Suggestions = { "#202832", "#172554", "#155E75", "#065F46", "#3F6212", "#854D0E", "#9A3412", "#9F1239", "#86198F", "#5B21B6", "#64748B", "#E2E8F0" };
        internal static bool TryNormalize(string text, out string hex)
        {
            hex = (text ?? "").Trim().ToUpperInvariant();
            if (!hex.StartsWith("#")) hex = "#" + hex;
            return System.Text.RegularExpressions.Regex.IsMatch(hex, "^#[0-9A-F]{6}$");
        }
        internal static bool LightBackground(string hex, bool fallback)
        {
            string normalized; if (!TryNormalize(hex, out normalized)) return fallback;
            var color = (Color)ColorConverter.ConvertFromString(normalized);
            return (.2126 * color.R + .7152 * color.G + .0722 * color.B) > 145;
        }
    }
}
