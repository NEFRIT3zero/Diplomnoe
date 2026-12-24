using System;
using System.Threading;

namespace PythonInterpreter
{
    /// <summary>
    /// Управляет приостановкой и отменой одного запуска интерпретатора.
    /// Методы Pause/Resume/Stop вызываются управляющим потоком,
    /// Checkpoint — рабочим потоком интерпретатора.
    /// </summary>
    public sealed class ExecutionController : IDisposable
    {
        private readonly object sync = new object();
        private readonly ManualResetEventSlim resumeEvent =
            new ManualResetEventSlim(true);
        private readonly CancellationTokenSource cancellation =
            new CancellationTokenSource();

        private int isPaused;
        private int isStopped;
        private int isDisposed;

        public bool IsPaused
        {
            get { return Volatile.Read(ref isPaused) == 1; }
        }

        public bool IsStopped
        {
            get { return Volatile.Read(ref isStopped) == 1; }
        }

        public void Pause()
        {
            lock (sync)
            {
                if (isStopped == 1 || isDisposed == 1 || isPaused == 1)
                    return;

                resumeEvent.Reset();
                Volatile.Write(ref isPaused, 1);
            }
        }

        public void Resume()
        {
            lock (sync)
            {
                if (isStopped == 1 || isDisposed == 1 || isPaused == 0)
                    return;

                Volatile.Write(ref isPaused, 0);
                resumeEvent.Set();
            }
        }

        public void Stop()
        {
            lock (sync)
            {
                if (isStopped == 1 || isDisposed == 1)
                    return;

                Volatile.Write(ref isStopped, 1);
                cancellation.Cancel();
                resumeEvent.Set();
            }
        }

        /// <summary>
        /// Вызывается интерпретатором на границах операций.
        /// Ожидает Resume либо немедленно выбрасывает отмену после Stop.
        /// </summary>
        public void Checkpoint()
        {
            cancellation.Token.ThrowIfCancellationRequested();
            resumeEvent.Wait(cancellation.Token);
            cancellation.Token.ThrowIfCancellationRequested();
        }

        public void Dispose()
        {
            lock (sync)
            {
                if (isDisposed == 1)
                    return;

                isDisposed = 1;
                resumeEvent.Set();
                resumeEvent.Dispose();
                cancellation.Dispose();
            }
        }
    }
}
