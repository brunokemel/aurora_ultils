using System;
using System.Runtime.InteropServices;

namespace AuroraDock
{
    internal sealed class DesktopEvents : IDisposable
    {
        delegate void WinEvent(IntPtr hook, uint kind, IntPtr hwnd, int objectId, int childId, uint thread, uint time);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first, uint last, IntPtr module, WinEvent callback, uint process, uint thread, uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
        readonly WinEvent callback;
        readonly Action changed;
        IntPtr foreground, location;
        public DesktopEvents(Action action)
        {
            changed = action; callback = Handle;
            foreground = SetWinEventHook(3, 3, IntPtr.Zero, callback, 0, 0, 2);
            location = SetWinEventHook(0x800B, 0x800B, IntPtr.Zero, callback, 0, 0, 2);
        }
        void Handle(IntPtr hook, uint kind, IntPtr hwnd, int objectId, int childId, uint thread, uint time)
        { if (kind == 3 || (objectId == 0 && childId == 0 && hwnd == Native.GetForegroundWindow())) changed(); }
        public void Dispose()
        {
            if (foreground != IntPtr.Zero) { UnhookWinEvent(foreground); foreground = IntPtr.Zero; }
            if (location != IntPtr.Zero) { UnhookWinEvent(location); location = IntPtr.Zero; }
        }
    }

    // Installed only while the indicator is visible. The callback does no layout or Win32 queries.
    internal sealed class EdgeMouseTrigger : IDisposable
    {
        delegate IntPtr MouseHook(int code, IntPtr message, IntPtr data);
        [StructLayout(LayoutKind.Sequential)] struct MouseData { public int X, Y; public uint Data, Flags, Time; public UIntPtr Extra; }
        [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, MouseHook callback, IntPtr module, uint thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
        readonly MouseHook callback;
        readonly Action entered;
        IntPtr hook;
        bool queued;
        public System.Windows.Rect Indicator, Monitor;
        public EdgeMouseTrigger(Action action)
        { entered = action; callback = Handle; hook = SetWindowsHookEx(14, callback, GetModuleHandle(null), 0); }
        internal static bool Contains(System.Windows.Rect indicator, System.Windows.Rect monitor, int x, int y)
        {
            return ActivationBounds(indicator, monitor).Contains(x, y);
        }
        internal static System.Windows.Rect ActivationBounds(System.Windows.Rect indicator, System.Windows.Rect monitor)
        {
            double scaleX = indicator.Width / 132, scaleY = indicator.Height / 5;
            double top = Math.Max(monitor.Top, indicator.Top - 12 * scaleY);
            var bounds = new System.Windows.Rect(indicator.Left - 16 * scaleX, top, indicator.Width + 32 * scaleX, Math.Max(0, monitor.Bottom - top));
            bounds.Intersect(monitor); return bounds;
        }
        IntPtr Handle(int code, IntPtr message, IntPtr data)
        {
            if (code >= 0 && message.ToInt32() == 0x0200 && !queued)
            {
                var point = (MouseData)Marshal.PtrToStructure(data, typeof(MouseData));
                if (Contains(Indicator, Monitor, point.X, point.Y)) { queued = true; entered(); }
            }
            return CallNextHookEx(hook, code, message, data);
        }
        public void Dispose() { if (hook != IntPtr.Zero) { UnhookWindowsHookEx(hook); hook = IntPtr.Zero; } }
    }
}
