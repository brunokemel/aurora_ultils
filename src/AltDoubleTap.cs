using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace AuroraDock
{
    // Observes key transitions without consuming or injecting any Windows input.
    internal sealed class AltTapGesture
    {
        bool down, clean;
        long pressedAt, previousTap = -1;
        /// <summary>Reconhece dois toques limpos; rejeita repetição, modificadores e entrada injetada.</summary>
        public bool Process(int key, bool pressed, bool injected, bool otherModifier, long milliseconds)
        {
            if (injected) { Reset(); return false; }
            bool alt = key == 0x12 || key == 0xA4 || key == 0xA5;
            if (!alt) { if (pressed) { clean = false; previousTap = -1; } return false; }
            if (pressed)
            {
                if (down) return false; // Ignore auto-repeat.
                down = true; clean = !otherModifier; pressedAt = milliseconds;
                if (otherModifier) previousTap = -1;
                return false;
            }
            if (!down) return false;
            down = false;
            if (!clean || otherModifier || milliseconds - pressedAt > 300) { previousTap = -1; return false; }
            if (previousTap >= 0 && milliseconds - previousTap <= 400) { previousTap = -1; return true; }
            previousTap = milliseconds; return false;
        }
        public void Reset() { down = clean = false; previousTap = -1; }
    }

    internal sealed class AltDoubleTap : IDisposable
    {
        delegate IntPtr KeyboardHook(int code, IntPtr message, IntPtr data);
        [StructLayout(LayoutKind.Sequential)] struct KeyData { public uint Key, Scan, Flags, Time; public UIntPtr Extra; }
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, KeyboardHook callback, IntPtr module, uint thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
        readonly AltTapGesture gesture = new AltTapGesture();
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly KeyboardHook callback;
        readonly Action toggle;
        IntPtr hook, foreground;
        public bool Available { get { return hook != IntPtr.Zero; } }
        public AltDoubleTap(Action action)
        {
            toggle = action; callback = Handle;
            hook = SetWindowsHookEx(13, callback, GetModuleHandle(null), 0);
        }
        static bool Pressed(int key) { return (GetAsyncKeyState(key) & 0x8000) != 0; }
        IntPtr Handle(int code, IntPtr message, IntPtr data)
        {
            if (code >= 0)
            {
                int kind = message.ToInt32();
                if (kind == 0x100 || kind == 0x104 || kind == 0x101 || kind == 0x105)
                {
                    IntPtr current = Native.GetForegroundWindow();
                    if (current != foreground) { gesture.Reset(); foreground = current; }
                    var key = (KeyData)Marshal.PtrToStructure(data, typeof(KeyData));
                    bool modifier = Pressed(0x10) || Pressed(0x11) || Pressed(0x5B) || Pressed(0x5C);
                    if (gesture.Process((int)key.Key, kind == 0x100 || kind == 0x104, (key.Flags & 0x10) != 0, modifier, clock.ElapsedMilliseconds)) toggle();
                }
            }
            return CallNextHookEx(hook, code, message, data);
        }
        public void Dispose() { if (hook != IntPtr.Zero) { UnhookWindowsHookEx(hook); hook = IntPtr.Zero; } }
    }
}
