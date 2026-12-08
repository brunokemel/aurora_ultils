using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace AuroraDock
{
    internal static class ShellTests
    {
        sealed class Platform : IShellPlatform
        {
            public readonly List<string> Events = new List<string>();
            public int Enables, Restores, Pulses;
            public bool FailEnable, Mutated, LastNative;
            public ShellRecoveryState Restored;
            public ShellRecoveryState Capture()
            {
                Events.Add("capture");
                using (var process = Process.GetCurrentProcess())
                    return new ShellRecoveryState { Token = Guid.NewGuid().ToString("N"), OwnerId = process.Id,
                        OwnerStart = process.StartTime.ToUniversalTime().Ticks, OriginalState = 2, OriginalVisible = true, ReservationTitle = "fake" };
            }
            public void Enable(ShellRecoveryState state, int height)
            { Events.Add("enable"); Enables++; Mutated = true; if (FailEnable) throw new InvalidOperationException("falha simulada de AppBar"); }
            public void Pulse(ShellRecoveryState state, int height, bool nativeVisible) { Pulses++; LastNative = nativeVisible; }
            public void Restore(ShellRecoveryState state) { Restores++; Mutated = false; Restored = state; }
            public void Dispose() { }
        }
        sealed class Guard : IRecoveryGuard
        {
            readonly Platform platform;
            public bool Fail, RecordReady;
            public Guard(Platform p) { platform = p; }
            public void Start(string path, ShellRecoveryState state)
            {
                platform.Events.Add("guard"); RecordReady = TaskbarRecovery.Read(path).Token == state.Token;
                if (Fail) throw new InvalidOperationException("falha simulada do guardião");
            }
        }
        public static void Run(string directory, Action<bool, string> check)
        {
            string path = Path.Combine(directory, "shell-test-" + Guid.NewGuid().ToString("N"));
            var platform = new Platform(); var guard = new Guard(platform);
            using (var manager = new TaskbarReplacement(path, platform, guard))
            {
                manager.SetEnabled(true, 70);
                check(manager.Enabled && guard.RecordReady && String.Join(",", platform.Events) == "capture,guard,enable", "recuperação persistida e guardião pronto antes de ocultar a barra");
                manager.SetEnabled(true, 70); check(platform.Enables == 1, "ativação repetida não recaptura estado original");
                manager.ShowNativeBriefly(); manager.Tick(70);
                check(manager.NativeShowing && platform.LastNative, "bandeja nativa tem revelação temporária");
                manager.SetEnabled(false, 70);
                check(!manager.Enabled && !platform.Mutated && platform.Restores == 1 && platform.Restored.OriginalState == 2 && platform.Restored.OriginalVisible,
                    "desativação restaura visibilidade e preferências anteriores");
                check(!File.Exists(TaskbarRecovery.FilePath(path)), "registro de recuperação removido após restauração");
                manager.SetEnabled(true, 70);
            }
            check(platform.Restores == 2 && !platform.Mutated, "encerramento restaura a barra sem depender da interface");

            var pausedPlatform = new Platform();
            using (var session = new TaskbarReplacement(path, pausedPlatform, new Guard(pausedPlatform)))
            {
                session.SetEnabled(true, 70);
                var dock = new DockWindow(DockConfig.Defaults(), new ConfigStore(path), true, session);
                dock.Pomodoro.Toggle(DateTime.UtcNow);
                dock.SetDockActive(false);
                check(!dock.DockActive && !session.Enabled && !pausedPlatform.Mutated && pausedPlatform.Restores == 1,
                    "pausar doca restaura a barra antes de ocultar a janela");
                check(!dock.AnimationRunning && !dock.PollingActive && !dock.Pomodoro.Running, "pausa remove Rendering e suspende polling e Pomodoro");
                dock.SetDockActive(false); check(pausedPlatform.Restores == 1, "pausa repetida não restaura a barra duas vezes");
                dock.SetDockActive(true); check(dock.DockActive && dock.Pomodoro.Running, "reativação preserva a sessão Pomodoro");
                dock.Close();
            }

            var failedGuardPlatform = new Platform(); var failedGuard = new Guard(failedGuardPlatform) { Fail = true };
            using (var manager = new TaskbarReplacement(path, failedGuardPlatform, failedGuard))
            {
                bool failed = false; try { manager.SetEnabled(true, 70); } catch (InvalidOperationException) { failed = true; }
                check(failed && failedGuardPlatform.Enables == 0 && !manager.Enabled && !File.Exists(TaskbarRecovery.FilePath(path)), "falha do guardião mantém barra original intacta");
            }
            var failedShell = new Platform { FailEnable = true };
            using (var manager = new TaskbarReplacement(path, failedShell, new Guard(failedShell)))
            {
                bool failed = false; try { manager.SetEnabled(true, 70); } catch (InvalidOperationException) { failed = true; }
                check(failed && failedShell.Restores == 1 && !failedShell.Mutated && !manager.Enabled, "falha parcial de substituição reverte alterações");
            }
            using (var process = Process.GetCurrentProcess())
                check(!TaskbarRecovery.OwnerAlive(new ShellRecoveryState { OwnerId = process.Id, OwnerStart = 0 }), "recuperação diferencia PID reutilizado por outro processo");
            check(TaskbarRecovery.Watch(TaskbarRecovery.FilePath(path), "outro-token") == 0, "guardião ignora sessões ausentes sem tocar no Windows");
            foreach (ShellAction action in Enum.GetValues(typeof(ShellAction)))
            {
                var inputs = ShellCommands.Build(action);
                check(inputs.Length == 4 && inputs[0].Value.Keyboard.Flags == 0 && inputs[3].Value.Keyboard.Flags == 2
                    && inputs[0].Value.Keyboard.Key == inputs[3].Value.Keyboard.Key && inputs[1].Value.Keyboard.Key == inputs[2].Value.Keyboard.Key,
                    "atalho de sistema pressiona e libera teclas: " + action);
            }
            check(Marshal.SizeOf(typeof(ShellCommands.Input)) == (IntPtr.Size == 8 ? 40 : 28), "estrutura SendInput compatível com a arquitetura do Windows");
        }
    }
}
