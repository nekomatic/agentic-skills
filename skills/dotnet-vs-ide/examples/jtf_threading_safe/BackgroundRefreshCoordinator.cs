using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Threading;

namespace Contoso.ThreadingDemo
{
    internal sealed class BackgroundRefreshCoordinator : IDisposable
    {
        private readonly JoinableTaskContext _context;
        private readonly JoinableTaskCollection _collection;
        private readonly JoinableTaskFactory _jtf;
        private readonly DocumentMetricsService _metrics;
        private readonly CancellationTokenSource _cts = new();
        private bool _disposed;

        public BackgroundRefreshCoordinator(JoinableTaskContext context)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _collection = _context.CreateCollection();
            _jtf = _context.CreateFactory(_collection);
            _metrics = new DocumentMetricsService(_jtf);
        }

        public void ScheduleRefresh(string content, Action<string> applyToUi)
        {
            if (_disposed)
            {
                return;
            }

            _jtf.RunAsync(() => RefreshAsync(content, applyToUi, _cts.Token))
                .FileAndForget("Contoso/ThreadingDemo/ScheduleRefresh");
        }

        public async Task DrainAsync()
        {
            _cts.Cancel();
            await _collection.JoinTillEmptyAsync().ConfigureAwait(false);
        }

        private async Task RefreshAsync(
            string content,
            Action<string> applyToUi,
            CancellationToken cancellationToken)
        {
            await TaskScheduler.Default;
            string summary = await _metrics.FormatAsync(content, cancellationToken).ConfigureAwait(false);

            await _jtf.SwitchToMainThreadAsync(cancellationToken);
            applyToUi(summary);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _cts.Cancel();
            _cts.Dispose();
        }
    }
}
