using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace AuroraDock
{
    internal sealed class WidgetSampler : IDisposable
    {
        CancellationTokenSource cancellation;
        public void Start(Action<DateTime, string, List<OpenWindow>> publish)
        {
            Stop(); cancellation = new CancellationTokenSource(); var token = cancellation.Token;
            Task.Run(async delegate
            {
                int tick = 0; string battery = "";
                while (!token.IsCancellationRequested)
                {
                    int delay = 1000;
                    try
                    {
                        if (tick % 30 == 0) battery = Native.Battery();
                        List<OpenWindow> windows = tick % 2 == 0 ? Native.Windows() : null;
                        if (!token.IsCancellationRequested) publish(DateTime.Now, battery, windows);
                        tick++;
                    }
                    catch (OperationCanceledException) { break; }
                    catch (Exception e)
                    {
                        Program.Log(e);
                        delay = 2000;
                    }
                    try { await Task.Delay(delay, token).ConfigureAwait(false); } catch (OperationCanceledException) { break; }
                }
            }, token);
        }
        public void Stop() { if (cancellation == null) return; cancellation.Cancel(); cancellation.Dispose(); cancellation = null; }
        public void Dispose() { Stop(); }
    }
}
