using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AuroraDock
{
    public class OpenWindow
    {
        public IntPtr Handle;
        public string Title;
        public string Path;
        public uint ProcessId;
        public bool Automated;
    }

    public static class Native
    {
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd, uint message, IntPtr wparam, IntPtr lparam);
        internal static bool WindowExists(IntPtr hwnd) { return IsWindow(hwnd); }
        internal static void RequestClose(IntPtr hwnd) { PostMessage(hwnd, 0x10, IntPtr.Zero, IntPtr.Zero); }
        internal static string WindowGroup(OpenWindow window)
        {
            string key = String.IsNullOrEmpty(window.Path) ? window.Handle.ToString() : window.Path;
            return window.Automated ? key + "|rpa|" + window.ProcessId : key;
        }
        static readonly Dictionary<uint, bool> automation = new Dictionary<uint, bool>();
        internal static bool AutomationCommand(string command)
        {
            return command.IndexOf("--enable-automation", StringComparison.OrdinalIgnoreCase) >= 0
                || command.IndexOf("--remote-debugging-pipe", StringComparison.OrdinalIgnoreCase) >= 0
                || command.IndexOf("--remote-debugging-port", StringComparison.OrdinalIgnoreCase) >= 0
                || command.IndexOf("-marionette", StringComparison.OrdinalIgnoreCase) >= 0;
        }
        static bool AutomatedBrowser(uint pid, string path)
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            if (name != "chrome" && name != "msedge" && name != "firefox" && name != "brave" && name != "chromium") return false;
            bool value; if (automation.TryGetValue(pid, out value)) return value;
            try
            {
                using (var search = new System.Management.ManagementObjectSearcher("SELECT CommandLine FROM Win32_Process WHERE ProcessId = " + pid))
                using (var results = search.Get())
                    foreach (System.Management.ManagementObject process in results)
                        using (process) { value = AutomationCommand(Convert.ToString(process["CommandLine"])); }
            }
            catch (System.Management.ManagementException) { }
            catch (UnauthorizedAccessException) { }
            catch (COMException) { }
            automation[pid] = value; return value;
        }
        delegate bool EnumProc(IntPtr hwnd, IntPtr param);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc callback, IntPtr param);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int size);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd, uint command);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLong")] static extern int SetWindowLong32(IntPtr hwnd, int index, int style);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")] static extern IntPtr SetWindowLong64(IntPtr hwnd, int index, IntPtr style);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hwnd, int command);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr hwnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd, StringBuilder name, int size);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr hwnd, IntPtr region, bool redraw);
        [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int left, int top, int right, int bottom, int ellipseWidth, int ellipseHeight);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr handle);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
        [DllImport("user32.dll")] static extern bool FlashWindowEx(ref FlashInfo info);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out int value, int size);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SHGetFileInfo(string path, uint attributes, out ShellInfo info, uint size, uint flags);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
        [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out PowerStatus status);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out PointNative point);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd, out RectNative rect);
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        [StructLayout(LayoutKind.Sequential)] struct PointNative { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct RectNative { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] struct FlashInfo { public uint Size; public IntPtr Window; public uint Flags, Count, Timeout; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct ShellInfo
        {
            public IntPtr Icon; public int Index; public uint Attributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string Type;
        }
        [StructLayout(LayoutKind.Sequential)] struct PowerStatus
        { public byte AC, Flag, Percent, Reserved; public uint Life, FullLife; }

        public static void SetToolWindow(Window window)
        {
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            int style = (GetWindowLong(hwnd, -20) | 0x80 | 0x08000000) & ~0x40000;
            if (IntPtr.Size == 8) SetWindowLong64(hwnd, -20, new IntPtr(style)); else SetWindowLong32(hwnd, -20, style);
        }
        public static bool IsToolWindow(Window window)
        { return (GetWindowLong(new WindowInteropHelper(window).Handle, -20) & 0x80) != 0; }
        internal static void HideFromTaskbar(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            int style = (GetWindowLong(hwnd, -20) | 0x80) & ~0x40000;
            if (IntPtr.Size == 8) SetWindowLong64(hwnd, -20, new IntPtr(style)); else SetWindowLong32(hwnd, -20, style);
        }
        public static bool HotKey(Window window) { return RegisterHotKey(new WindowInteropHelper(window).Handle, 1, 0x4000 | 0x2 | 0x1, 0x44); }
        public static bool PointerNear(Window window)
        {
            PointNative p; RectNative rect;
            return GetCursorPos(out p) && GetWindowRect(new WindowInteropHelper(window).Handle, out rect)
                && p.X >= rect.Left - 10 && p.X <= rect.Right + 10 && p.Y >= rect.Top - 8 && p.Y <= rect.Bottom + 8;
        }
        internal static bool TryCursor(out Point position)
        { PointNative point; bool found = GetCursorPos(out point); position = new Point(point.X, point.Y); return found; }
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        internal static bool LeftMousePressed { get { return (GetAsyncKeyState(1) & 0x8000) != 0; } }
        internal static bool PointerNear(FrameworkElement element)
        {
            PointNative p;
            if (!element.IsVisible || !GetCursorPos(out p)) return false;
            Point origin = element.PointToScreen(new Point(0, 0));
            Point end = element.PointToScreen(new Point(element.ActualWidth, element.ActualHeight));
            return p.X >= origin.X - 8 && p.X <= end.X + 8 && p.Y >= origin.Y - 6 && p.Y <= end.Y + 8;
        }
        public static bool ForegroundFullscreen()
        {
            IntPtr foreground = GetForegroundWindow(); RectNative r;
            if (foreground == IntPtr.Zero || IsIconic(foreground) || !IsWindowVisible(foreground) || !GetWindowRect(foreground, out r)) return false;
            var name = new StringBuilder(256); GetClassName(foreground, name, name.Capacity);
            var bounds = System.Windows.Forms.Screen.FromHandle(foreground).Bounds;
            // A maximized framed window can cover the monitor when the taskbar auto-hides.
            // It is still a normal window, not an exclusive/borderless fullscreen surface.
            bool framedMaximized = IsZoomed(foreground) && (GetWindowLong(foreground, -16) & 0x00C00000) != 0;
            return bounds == System.Windows.Forms.Screen.PrimaryScreen.Bounds && IsFullscreenBounds(name.ToString(),
                new Rect(r.Left, r.Top, Math.Max(0, r.Right - r.Left), Math.Max(0, r.Bottom - r.Top)),
                new Rect(bounds.Left, bounds.Top, bounds.Width, bounds.Height), framedMaximized);
        }
        internal static bool IsFullscreenBounds(string className, Rect window, Rect monitor, bool framedMaximized)
        {
            if (className == "Progman" || className == "WorkerW" || framedMaximized || window.IsEmpty) return false;
            return Math.Abs(window.Left - monitor.Left) <= 1 && Math.Abs(window.Top - monitor.Top) <= 1
                && Math.Abs(window.Right - monitor.Right) <= 1 && Math.Abs(window.Bottom - monitor.Bottom) <= 1;
        }
        internal static bool? ClassifyDesktop(string className, bool ownWindow, bool dockWindow = true)
        {
            if (ownWindow && !dockWindow) return false;
            if (ownWindow || className == "Shell_TrayWnd" || className == "NotifyIconOverflowWindow") return null;
            return className == "Progman" || className == "WorkerW";
        }
        internal static bool? DesktopForeground(IntPtr dockHandle)
        {
            IntPtr foreground = GetForegroundWindow();
            if (foreground == IntPtr.Zero || !IsWindowVisible(foreground) || IsIconic(foreground)) return null;
            var name = new StringBuilder(256); GetClassName(foreground, name, name.Capacity);
            uint processId; GetWindowThreadProcessId(foreground, out processId);
            using (var process = Process.GetCurrentProcess())
            {
                bool own = processId == process.Id;
                // Personalization and native dialogs count as apps; only the dock preserves context.
                return ClassifyDesktop(name.ToString(), own, foreground == dockHandle);
            }
        }
        internal static void KeepTopmost(IntPtr hwnd)
        { if (hwnd != IntPtr.Zero) SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, 0x10 | 0x02 | 0x01); }
        internal static void KeepTopmost(Window window)
        {
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (window.IsVisible) KeepTopmost(hwnd);
        }
        internal static void DisableNonClientEffects(IntPtr hwnd)
        {
            // Disable the rectangular non-client shadow/border of the native blur host.
            int disabled = 1; DwmSetWindowAttribute(hwnd, 2, ref disabled, sizeof(int));
            int noRound = 1; DwmSetWindowAttribute(hwnd, 33, ref noRound, sizeof(int));
            int noBorder = -2; DwmSetWindowAttribute(hwnd, 34, ref noBorder, sizeof(int));
        }
        internal static bool SetRoundedRegion(IntPtr hwnd, Rect pixels, double radiusX, double radiusY)
        {
            IntPtr region = CreateRoundRectRgn((int)Math.Round(pixels.Left), (int)Math.Round(pixels.Top),
                (int)Math.Round(pixels.Right), (int)Math.Round(pixels.Bottom),
                Math.Max(1, (int)Math.Round(radiusX * 2)), Math.Max(1, (int)Math.Round(radiusY * 2)));
            if (region == IntPtr.Zero) return false;
            bool transferred = false;
            try
            {
                // SetWindowRgn takes ownership only on success.
                transferred = SetWindowRgn(hwnd, region, true) != 0;
                return transferred; // Windows owns the region after success.
            }
            finally { if (!transferred) DeleteObject(region); }
        }
        internal static bool PointerAtBottomEdge()
        {
            PointNative point; if (!GetCursorPos(out point)) return false;
            var monitor = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
            return point.X >= monitor.Left && point.X < monitor.Right && point.Y >= monitor.Bottom - 1 && point.Y < monitor.Bottom;
        }
        static string Title(IntPtr hwnd)
        { var b = new StringBuilder(512); GetWindowText(hwnd, b, b.Capacity); return b.ToString(); }
        public static List<OpenWindow> Windows()
        {
            var result = new List<OpenWindow>();
            EnumWindows(delegate(IntPtr hwnd, IntPtr param)
            {
                if (!IsWindowVisible(hwnd) || GetWindow(hwnd, 4) != IntPtr.Zero || (GetWindowLong(hwnd, -20) & 0x80) != 0) return true;
                int cloaked; if (DwmGetWindowAttribute(hwnd, 14, out cloaked, sizeof(int)) == 0 && cloaked != 0) return true;
                string title = Title(hwnd); if (title.Length == 0 || title == "Program Manager") return true;
                uint pid; GetWindowThreadProcessId(hwnd, out pid); if (pid == Process.GetCurrentProcess().Id) return true;
                string path = "";
                try { using (var process = Process.GetProcessById((int)pid)) path = process.MainModule.FileName; }
                catch (System.ComponentModel.Win32Exception) { } catch (InvalidOperationException) { } catch (ArgumentException) { }
                result.Add(new OpenWindow { Handle = hwnd, Title = title, Path = path, ProcessId = pid,
                    Automated = AutomatedBrowser(pid, path) }); return true;
            }, IntPtr.Zero);
            var stale = new List<uint>();
            foreach (var pid in automation.Keys) if (!result.Exists(w => w.ProcessId == pid)) stale.Add(pid);
            foreach (var pid in stale) automation.Remove(pid);
            return result;
        }
        public static void Activate(IntPtr hwnd)
        {
            if (IsIconic(hwnd)) ShowWindow(hwnd, 9);
            if (!SetForegroundWindow(hwnd))
            {
                FlashInfo info = new FlashInfo { Size = (uint)Marshal.SizeOf(typeof(FlashInfo)), Window = hwnd, Flags = 3, Count = 3 };
                FlashWindowEx(ref info);
            }
        }
        public static void ToggleWindow(IntPtr hwnd)
        { if (GetForegroundWindow() == hwnd && !IsIconic(hwnd)) ShowWindow(hwnd, 6); else Activate(hwnd); }
        static readonly Dictionary<string, ImageSource> icons = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
        public static ImageSource IconFor(string path)
        {
            if (String.IsNullOrEmpty(path) || (!System.IO.File.Exists(path) && !System.IO.Directory.Exists(path))) return null;
            ImageSource cached; if (icons.TryGetValue(path, out cached)) return cached;
            ShellInfo info;
            if (SHGetFileInfo(path, 0, out info, (uint)Marshal.SizeOf(typeof(ShellInfo)), 0x100) == IntPtr.Zero || info.Icon == IntPtr.Zero) return null;
            try
            {
                // Own the pixels before releasing HICON; Windows may reuse that handle for another application.
                var source = Imaging.CreateBitmapSourceFromHIcon(info.Icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                int stride = (source.PixelWidth * source.Format.BitsPerPixel + 7) / 8;
                var pixels = new byte[stride * source.PixelHeight];
                source.CopyPixels(pixels, stride, 0);
                var image = BitmapSource.Create(source.PixelWidth, source.PixelHeight, source.DpiX, source.DpiY,
                    source.Format, source.Palette, pixels, stride);
                image.Freeze(); icons[path] = image; return image;
            }
            finally { DestroyIcon(info.Icon); }
        }
        public static string Battery()
        {
            PowerStatus p;
            if (!GetSystemPowerStatus(out p) || p.Flag == 255) return "Indisponível";
            if ((p.Flag & 128) != 0) return "Na tomada";
            if (p.Percent == 255) return "Carregando";
            return p.Percent + "%";
        }
    }

}
