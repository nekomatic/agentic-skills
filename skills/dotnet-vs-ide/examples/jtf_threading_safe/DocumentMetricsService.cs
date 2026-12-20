using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.Threading;

namespace Contoso.ThreadingDemo
{
    internal sealed record DocumentMetrics(int LineCount, int CharacterCount);

    internal sealed class DocumentMetricsService
    {
        private readonly AsyncLazy<string> _labelPrefix;

        public DocumentMetricsService(JoinableTaskFactory jtf)
        {
            if (jtf is null)
            {
                throw new ArgumentNullException(nameof(jtf));
            }

            // Use AsyncLazy<T> with JTF instead of Lazy<Task<T>> (VSTHRD011).
            _labelPrefix = new AsyncLazy<string>(async () =>
            {
                await TaskScheduler.Default;
                return "Metrics";
            }, jtf);
        }

        public async Task<string> FormatAsync(string content, CancellationToken cancellationToken)
        {
            await TaskScheduler.Default;
            cancellationToken.ThrowIfCancellationRequested();

            int lines = 1;
            foreach (char ch in content)
            {
                if (ch == '\n')
                {
                    lines++;
                }
            }

            var metrics = new DocumentMetrics(lines, content.Length);
            string prefix = await _labelPrefix.GetValueAsync(cancellationToken).ConfigureAwait(false);
            return $"{prefix}: {metrics.LineCount} lines, {metrics.CharacterCount} chars";
        }
    }
}
