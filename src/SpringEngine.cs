using System;
using System.Diagnostics;
using System.Windows.Media;

namespace AuroraDock
{
    /// <summary>Estado e integração de uma mola amortecida; Step recebe segundos e indica movimento restante.</summary>
    internal sealed class SpringValue
    {
        public double Value, Target, Velocity;
        public SpringValue(double value) { Value = Target = value; }
        public bool Step(double dt)
        {
            // Substeps keep the semi-implicit integrator stable after a delayed frame.
            dt = Math.Max(0, Math.Min(.05, dt));
            int steps = Math.Max(1, (int)Math.Ceiling(dt / .008));
            double step = dt / steps;
            for (int i = 0; i < steps; i++) { Velocity += (350 * (Target - Value) - 22 * Velocity) * step; Value += Velocity * step; }
            if (Math.Abs(Target - Value) < .001 && Math.Abs(Velocity) < .01) { Value = Target; Velocity = 0; return false; }
            return true;
        }
        public void Snap(double value) { Value = Target = value; Velocity = 0; }
    }
    /// <summary>Assina Rendering somente durante movimento, evitando trabalho por frame em repouso.</summary>
    internal sealed class SpringEngine : IDisposable
    {
        readonly Func<double, bool> frame;
        readonly Stopwatch clock = new Stopwatch();
        double previous;
        TimeSpan lastRendering = TimeSpan.MinValue;
        public bool Running { get; private set; }
        public SpringEngine(Func<double, bool> render) { frame = render; }
        /// <summary>Inicia o relógio e a assinatura de renderização sem duplicar callbacks.</summary>
        public void Wake()
        {
            if (Running) return;
            Running = true; previous = 0; lastRendering = TimeSpan.MinValue; clock.Restart(); CompositionTarget.Rendering += Render;
        }
        void Render(object sender, EventArgs args)
        {
            var rendering = args as RenderingEventArgs;
            if (rendering != null && rendering.RenderingTime == lastRendering) return;
            if (rendering != null) lastRendering = rendering.RenderingTime;
            double now = clock.Elapsed.TotalSeconds, dt = Math.Min(.05, Math.Max(0, now - previous)); previous = now;
            Step(dt);
        }
        internal void Step(double dt) { if (!frame(Math.Min(.05, Math.Max(0, dt)))) Stop(); }
        public void Stop() { if (!Running) return; CompositionTarget.Rendering -= Render; Running = false; clock.Stop(); }
        public void Dispose() { Stop(); }
    }
}
