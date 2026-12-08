using System;

namespace AuroraDock
{
    /// <summary>Cronômetro Pomodoro independente da interface; o chamador fornece o horário para permitir testes.</summary>
    public class FocusTimer
    {
        public int DurationSeconds { get; private set; }
        public double RemainingSeconds { get; private set; }
        public bool Running { get; private set; }
        DateTime last;
        public FocusTimer(int minutes) { Reset(minutes); }
        public void Reset(int minutes) { DurationSeconds = minutes * 60; RemainingSeconds = DurationSeconds; Running = false; }
        /// <summary>Alterna execução e pausa sem descartar o tempo restante.</summary>
        public void Toggle(DateTime now)
        {
            if (Running) { Tick(now); Running = false; return; }
            if (RemainingSeconds <= 0) RemainingSeconds = DurationSeconds;
            Running = true; last = now;
        }
        /// <summary>Atualiza o tempo decorrido e sinaliza a conclusão de um ciclo.</summary>
        public bool Tick(DateTime now)
        {
            if (!Running) return false;
            RemainingSeconds = Math.Max(0, RemainingSeconds - Math.Max(0, (now - last).TotalSeconds)); last = now;
            if (RemainingSeconds > 0) return false;
            Running = false; return true;
        }
        public string Display
        {
            get
            {
                int seconds = (int)Math.Ceiling(RemainingSeconds);
                return (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00");
            }
        }
    }
}
