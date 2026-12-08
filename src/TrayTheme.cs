using System.Drawing;
using Forms = System.Windows.Forms;

namespace AuroraDock
{
    internal static class TrayTheme
    {
        static Color ColorOf(string key)
        { var c = ((System.Windows.Media.SolidColorBrush)UiTheme.Get(key)).Color; return Color.FromArgb(c.R, c.G, c.B); }
        sealed class Colors : Forms.ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return ColorOf("BrushSurfacePrimary"); } }
            public override Color MenuItemSelected { get { return ColorOf("BrushSurfaceHover"); } }
            public override Color MenuItemBorder { get { return ColorOf("BrushBorderSubtle"); } }
            public override Color MenuBorder { get { return ColorOf("BrushBorderSubtle"); } }
            public override Color MenuItemSelectedGradientBegin { get { return MenuItemSelected; } }
            public override Color MenuItemSelectedGradientEnd { get { return MenuItemSelected; } }
            public override Color MenuItemPressedGradientBegin { get { return MenuItemSelected; } }
            public override Color MenuItemPressedGradientMiddle { get { return MenuItemSelected; } }
            public override Color MenuItemPressedGradientEnd { get { return MenuItemSelected; } }
            public override Color SeparatorDark { get { return MenuBorder; } }
            public override Color SeparatorLight { get { return ToolStripDropDownBackground; } }
        }
        public static void Apply(Forms.ContextMenuStrip menu)
        {
            menu.Renderer = new Forms.ToolStripProfessionalRenderer(new Colors());
            menu.BackColor = ColorOf("BrushSurfacePrimary"); menu.ForeColor = ColorOf("BrushTextPrimary");
            foreach (Forms.ToolStripItem item in menu.Items) { item.BackColor = menu.BackColor; item.ForeColor = menu.ForeColor; }
        }
    }
}
