using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Threading;
using System.Xml.Serialization;
using Forms = System.Windows.Forms;

namespace AuroraDock
{
    /// <summary>Snapshot da barra original e identidade da sessão que tem direito de restaurá-la.</summary>
    public class ShellRecoveryState
    {
        public string Token { get; set; }
        public int OwnerId { get; set; }
        public long OwnerStart { get; set; }
        public uint OriginalState { get; set; }
        public bool OriginalVisible { get; set; }
        public long ReservationHandle { get; set; }
        public string ReservationTitle { get; set; }
    }

    // Fronteira injetável: os testes de recuperação não precisam modificar o Explorer real.
    internal interface IShellPlatform : IDisposable
    {
        ShellRecoveryState Capture();
        void Enable(ShellRecoveryState state, int height);
        void Pulse(ShellRecoveryState state, int height, bool nativeVisible);
        void Restore(ShellRecoveryState state);
    }
    internal interface IRecoveryGuard { void Start(string path, ShellRecoveryState state); }

    public static class TaskbarRecovery
    {
        public static string FilePath(string directory) { return Path.Combine(directory, "taskbar-session.xml"); }
        static string SignalName { get { return @"Local\AuroraDock-Restore-" + System.Security.Principal.WindowsIdentity.GetCurrent().User.Value; } }
        internal static EventWaitHandle OpenSignal() { return new EventWaitHandle(false, EventResetMode.ManualReset, SignalName); }
        public static void Save(string path, ShellRecoveryState state)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var stream = File.Create(path + ".tmp")) new XmlSerializer(typeof(ShellRecoveryState)).Serialize(stream, state);
            if (File.Exists(path)) File.Replace(path + ".tmp", path, null); else File.Move(path + ".tmp", path);
        }
        public static ShellRecoveryState Read(string path)
        {
            if (!File.Exists(path)) return null;
            try
            {
                using (var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    return (ShellRecoveryState)new XmlSerializer(typeof(ShellRecoveryState)).Deserialize(stream);
            }
            catch (FileNotFoundException) { return null; } catch (DirectoryNotFoundException) { return null; }
        }
        // PID pode ser reutilizado; a hora de início impede confundir outra instância com o dono original.
        public static bool OwnerAlive(ShellRecoveryState state)
        {
            try
            {
                using (var process = Process.GetProcessById(state.OwnerId))
                    return !process.HasExited && process.StartTime.ToUniversalTime().Ticks == state.OwnerStart;
            }
            catch (ArgumentException) { return false; } catch (InvalidOperationException) { return false; }
            catch (Win32Exception) { return true; }
        }
        internal static bool IsCurrent(string path, string token)
        { var current = Read(path); return current != null && current.Token == token; }
        internal static void Clear(string path, string token)
        {
            if (IsCurrent(path, token)) File.Delete(path);
            string ready = path + "." + token + ".ready";
            if (File.Exists(ready)) File.Delete(ready);
        }
        /// <summary>Restaura uma sessão abandonada somente quando o processo proprietário não está ativo.</summary>
        public static void RecoverStale(string directory)
        {
            string path = FilePath(directory); var state = Read(path);
            if (state == null || OwnerAlive(state)) return;
            TaskbarApi.RestoreSnapshot(state); Clear(path, state.Token);
        }
        /// <summary>Sinaliza a instância ativa e tenta restaurar imediatamente a barra original.</summary>
        public static void EmergencyRestore(string directory)
        {
            using (var signal = OpenSignal()) signal.Set();
            string path = FilePath(directory); var state = Read(path);
            if (state != null)
            {
                TaskbarApi.RestoreSnapshot(state);
                if (!OwnerAlive(state)) Clear(path, state.Token);
            }
            else TaskbarApi.ShowPrimary();
        }
        // Executado em processo separado; o token impede restaurar ou apagar uma sessão mais recente.
        public static int Watch(string path, string token)
        {
            var state = Read(path);
            if (state == null || state.Token != token) return 0;
            Process owner = null;
            try
            {
                try { owner = Process.GetProcessById(state.OwnerId); } catch (ArgumentException) { }
                if (owner != null && owner.StartTime.ToUniversalTime().Ticks != state.OwnerStart) { owner.Dispose(); owner = null; }
                File.WriteAllText(path + "." + token + ".ready", "ready");
                while (owner != null && !owner.WaitForExit(750)) if (!IsCurrent(path, token)) return 0;
                if (IsCurrent(path, token)) { TaskbarApi.RestoreSnapshot(state); Clear(path, token); }
                return 0;
            }
            finally { if (owner != null) owner.Dispose(); }
        }
    }

    internal sealed class RecoveryGuard : IRecoveryGuard
    {
        public void Start(string path, ShellRecoveryState state)
        {
            string exe = Assembly.GetExecutingAssembly().Location;
            var info = new ProcessStartInfo(exe, "--watchdog \"" + path + "\" " + state.Token)
            { UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden };
            using (var process = Process.Start(info))
            {
                string ready = path + "." + state.Token + ".ready";
                Stopwatch deadline = Stopwatch.StartNew();
                while (deadline.ElapsedMilliseconds < 4000)
                {
                    if (File.Exists(ready)) return;
                    if (process.WaitForExit(40)) break;
                }
                throw new InvalidOperationException("A proteção de recuperação não iniciou. A barra original foi mantida.");
            }
        }
    }

    internal sealed class TaskbarReplacement : IDisposable
    {
        readonly string path;
        readonly IShellPlatform platform;
        readonly IRecoveryGuard guard;
        readonly EventWaitHandle signal;
        ShellRecoveryState state;
        DateTime nativeUntil;
        public bool Enabled { get { return state != null; } }
        public bool NativeShowing { get { return Enabled && DateTime.UtcNow < nativeUntil; } }
        public bool RestoreRequested { get; private set; }
        public TaskbarReplacement(string directory) : this(directory, new WindowsShellPlatform(), new RecoveryGuard()) { }
        internal TaskbarReplacement(string directory, IShellPlatform shellPlatform, IRecoveryGuard recoveryGuard)
        {
            path = TaskbarRecovery.FilePath(directory); platform = shellPlatform; guard = recoveryGuard;
            signal = platform is WindowsShellPlatform ? TaskbarRecovery.OpenSignal() : new EventWaitHandle(false, EventResetMode.ManualReset);
        }
        public void SetEnabled(bool enabled, int height)
        {
            if (!enabled) { Disable(); return; }
            if (Enabled) { platform.Pulse(state, height, NativeShowing); return; }
            signal.Reset(); RestoreRequested = false;
            ShellRecoveryState captured = platform.Capture(); bool mutationBegan = false;
            try
            {
                TaskbarRecovery.Save(path, captured);
                guard.Start(path, captured);
                mutationBegan = true; platform.Enable(captured, height); state = captured;
            }
            catch
            {
                if (mutationBegan) platform.Restore(captured);
                TaskbarRecovery.Clear(path, captured.Token); throw;
            }
        }
        public void Tick(int height)
        {
            if (!Enabled) return;
            if (signal.WaitOne(0)) { RestoreRequested = true; Disable(); return; }
            platform.Pulse(state, height, NativeShowing);
        }
        public void ShowNativeBriefly()
        { if (Enabled) { nativeUntil = DateTime.UtcNow.AddSeconds(15); platform.Pulse(state, 2, true); } }
        void Disable()
        {
            if (state == null) return;
            var original = state;
            platform.Restore(original);
            TaskbarRecovery.Clear(path, original.Token); state = null; nativeUntil = DateTime.MinValue;
        }
        public void Dispose()
        {
            try { Disable(); }
            finally { platform.Dispose(); signal.Dispose(); }
        }
    }

    internal sealed class WindowsShellPlatform : IShellPlatform
    {
        ReservationWindow reservation;
        public ShellRecoveryState Capture()
        {
            if (!TaskbarApi.Available) throw new InvalidOperationException("A barra do Explorer não está acessível nesta área de trabalho. Execute o Aurora na sessão normal do Windows.");
            if (reservation != null) reservation.Dispose();
            string token = Guid.NewGuid().ToString("N"); reservation = new ReservationWindow("Aurora reservation " + token);
            using (var process = Process.GetCurrentProcess())
                return new ShellRecoveryState { Token = token, OwnerId = process.Id, OwnerStart = process.StartTime.ToUniversalTime().Ticks,
                    OriginalState = TaskbarApi.State(), OriginalVisible = TaskbarApi.PrimaryVisible(),
                    ReservationHandle = reservation.Handle.ToInt64(), ReservationTitle = "Aurora reservation " + token };
        }
        public void Enable(ShellRecoveryState state, int height)
        { TaskbarApi.SetState(state.OriginalState | 1); reservation.Register(height); TaskbarApi.HidePrimary(); }
        public void Pulse(ShellRecoveryState state, int height, bool nativeVisible)
        {
            if (nativeVisible) { TaskbarApi.SetState(state.OriginalState & ~1u); TaskbarApi.ShowPrimary(); }
            else { TaskbarApi.SetState(state.OriginalState | 1); TaskbarApi.HidePrimary(); }
            reservation.Register(height);
        }
        public void Restore(ShellRecoveryState state)
        { if (reservation != null) reservation.Remove(); TaskbarApi.RestoreSnapshot(state); }
        public void Dispose() { if (reservation != null) { reservation.Dispose(); reservation = null; } }
    }

    internal static class TaskbarApi
    {
        [StructLayout(LayoutKind.Sequential)] internal struct Rect { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] internal struct Data
        { public uint Size; public IntPtr Window; public uint Callback, Edge; public Rect Bounds; public IntPtr Param; }
        [DllImport("shell32.dll")] internal static extern UIntPtr SHAppBarMessage(uint message, ref Data data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern IntPtr FindWindow(string className, string title);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int count);
        [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll")] internal static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte alpha, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern uint RegisterWindowMessage(string message);
        [StructLayout(LayoutKind.Sequential)] struct MonitorInfo { public uint Size; public Rect Monitor, Work; public uint Flags; }
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(System.Drawing.Point point, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
        internal static int WorkAreaBottom()
        {
            var info = new MonitorInfo { Size = (uint)Marshal.SizeOf(typeof(MonitorInfo)) };
            if (!GetMonitorInfo(MonitorFromPoint(new System.Drawing.Point(0, 0), 1), ref info)) throw new Win32Exception();
            return info.Work.Bottom;
        }
        internal static Data For(IntPtr hwnd) { return new Data { Size = (uint)Marshal.SizeOf(typeof(Data)), Window = hwnd }; }
        internal static bool Available { get { return FindWindow("Shell_TrayWnd", null) != IntPtr.Zero; } }
        internal static uint State() { var data = For(FindWindow("Shell_TrayWnd", null)); return SHAppBarMessage(4, ref data).ToUInt32(); }
        internal static bool PrimaryVisible() { return IsWindowVisible(FindWindow("Shell_TrayWnd", null)); }
        internal static void SetState(uint state)
        {
            if (State() == state) return;
            var data = For(FindWindow("Shell_TrayWnd", null)); data.Param = new IntPtr(state); SHAppBarMessage(10, ref data);
        }
        internal static void HidePrimary() { IntPtr hwnd = FindWindow("Shell_TrayWnd", null); if (IsWindowVisible(hwnd)) Native.ShowWindow(hwnd, 0); }
        internal static void ShowPrimary() { IntPtr hwnd = FindWindow("Shell_TrayWnd", null); if (hwnd != IntPtr.Zero) Native.ShowWindow(hwnd, 8); }
        internal static void RestoreSnapshot(ShellRecoveryState state)
        {
            IntPtr reservation = new IntPtr(state.ReservationHandle);
            var title = new StringBuilder(160); GetWindowText(reservation, title, title.Capacity);
            if (reservation != IntPtr.Zero && (!IsWindow(reservation) || (state.ReservationTitle != null && title.ToString() == state.ReservationTitle)))
            { var data = For(reservation); SHAppBarMessage(1, ref data); }
            SetState(state.OriginalState);
            if (state.OriginalVisible) ShowPrimary(); else HidePrimary();
        }
    }

    internal sealed class ReservationWindow : Forms.NativeWindow, IDisposable
    {
        const int CallbackMessage = 0x8042;
        readonly uint taskbarCreated = TaskbarApi.RegisterWindowMessage("TaskbarCreated");
        readonly Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
        bool registered, enabled, positioning, disposed, pending;
        int height;
        public ReservationWindow(string title)
        {
            CreateHandle(new Forms.CreateParams { Caption = title, Style = unchecked((int)0x80000000), ExStyle = 0x080800A0, Width = 1, Height = 1 });
            TaskbarApi.SetLayeredWindowAttributes(Handle, 0, 0, 2);
        }
        public void Register(int reservedHeight)
        {
            if (disposed) return;
            if (reservedHeight <= 0)
            {
                enabled = false; height = 0;
                if (registered) { var data = TaskbarApi.For(Handle); TaskbarApi.SHAppBarMessage(1, ref data); registered = false; }
                TaskbarApi.SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x10 | 0x80);
                return;
            }
            enabled = true;
            bool changed = height != reservedHeight; height = reservedHeight;
            if (!registered)
            {
                var data = TaskbarApi.For(Handle); data.Callback = CallbackMessage;
                if (TaskbarApi.SHAppBarMessage(0, ref data) == UIntPtr.Zero) throw new InvalidOperationException("O Windows recusou a reserva de espaço para a barra.");
                registered = true; changed = true;
            }
            if (changed) Position();
        }
        void Position()
        {
            if (!registered || positioning || disposed) return;
            positioning = true;
            try
            {
                var screen = Forms.Screen.PrimaryScreen.Bounds;
                var data = TaskbarApi.For(Handle); data.Edge = 3;
                data.Bounds = new TaskbarApi.Rect { Left = screen.Left, Top = screen.Top, Right = screen.Right, Bottom = screen.Bottom };
                TaskbarApi.SHAppBarMessage(2, ref data); data.Bounds.Top = data.Bounds.Bottom - height;
                TaskbarApi.SHAppBarMessage(3, ref data);
                TaskbarApi.SetWindowPos(Handle, new IntPtr(1), data.Bounds.Left, data.Bounds.Top, data.Bounds.Right - data.Bounds.Left, height, 0x10 | 0x40);
            }
            finally { positioning = false; }
        }
        protected override void WndProc(ref Forms.Message message)
        {
            if ((uint)message.Msg == taskbarCreated && enabled) { registered = false; QueuePosition(); }
            else if ((message.Msg == CallbackMessage && message.WParam.ToInt32() == 1) || message.Msg == 0x007E) QueuePosition();
            base.WndProc(ref message);
        }
        void QueuePosition()
        {
            if (pending || disposed || positioning || !enabled) return;
            pending = true; dispatcher.BeginInvoke(new Action(delegate { pending = false; if (disposed || !enabled) return; Register(height); Position(); }));
        }
        public void Remove()
        { enabled = false; if (!registered) return; registered = false; var data = TaskbarApi.For(Handle); TaskbarApi.SHAppBarMessage(1, ref data); }
        public void Dispose() { if (disposed) return; Remove(); disposed = true; DestroyHandle(); }
    }

    public enum ShellAction { Start, Search, QuickSettings, Notifications, Desktop, TaskView }
    public static class ShellCommands
    {
        [StructLayout(LayoutKind.Sequential)] internal struct Keyboard { public ushort Key, Scan; public uint Flags, Time; public UIntPtr Extra; }
        [StructLayout(LayoutKind.Sequential)] struct Mouse { public int X, Y; public uint Data, Flags, Time; public UIntPtr Extra; }
        [StructLayout(LayoutKind.Explicit)] internal struct InputUnion { [FieldOffset(0)] public Keyboard Keyboard; [FieldOffset(0)] Mouse Mouse; }
        [StructLayout(LayoutKind.Sequential)] internal struct Input { public uint Type; public InputUnion Value; }
        [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint count, Input[] inputs, int size);
        internal static Input[] Build(ShellAction action)
        {
            ushort[] keys;
            switch (action)
            {
                case ShellAction.Start: keys = new ushort[] { 0x11, 0x1B }; break;
                case ShellAction.Search: keys = new ushort[] { 0x5B, 0x53 }; break;
                case ShellAction.QuickSettings: keys = new ushort[] { 0x5B, 0x41 }; break;
                case ShellAction.Notifications: keys = new ushort[] { 0x5B, (ushort)(Environment.OSVersion.Version.Build >= 22000 ? 0x4E : 0x41) }; break;
                case ShellAction.Desktop: keys = new ushort[] { 0x5B, 0x44 }; break;
                default: keys = new ushort[] { 0x5B, 0x09 }; break;
            }
            var inputs = new Input[keys.Length * 2];
            for (int i = 0; i < keys.Length; i++)
            {
                inputs[i] = new Input { Type = 1, Value = new InputUnion { Keyboard = new Keyboard { Key = keys[i] } } };
                inputs[inputs.Length - 1 - i] = new Input { Type = 1, Value = new InputUnion { Keyboard = new Keyboard { Key = keys[i], Flags = 2 } } };
            }
            return inputs;
        }
        public static bool Execute(ShellAction action)
        { var inputs = Build(action); return SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(Input))) == inputs.Length; }
    }
}
