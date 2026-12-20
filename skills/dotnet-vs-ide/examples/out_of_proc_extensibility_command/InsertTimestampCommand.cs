using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Microsoft;
using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Commands;

namespace Contoso.TimestampExtension
{
    [VisualStudioContribution]
    internal sealed class InsertTimestampCommand : Command
    {
        private readonly TraceSource _logger;
        private readonly ITimestampFormatter _formatter;

        public InsertTimestampCommand(TraceSource logger, ITimestampFormatter formatter)
        {
            _logger = Requires.NotNull(logger, nameof(logger));
            _formatter = Requires.NotNull(formatter, nameof(formatter));
        }

        public override CommandConfiguration CommandConfiguration => new("Insert UTC Timestamp")
        {
            Placements = [CommandPlacement.KnownPlacements.ExtensionsMenu],
            Icon = new(ImageMoniker.KnownValues.Time, IconSettings.IconAndText),
            VisibleWhen = ActivationConstraint.ClientContext(
                ClientContextKey.Shell.ActiveEditorContentType,
                ".+"),
        };

        public override async Task ExecuteCommandAsync(
            IClientContext context,
            CancellationToken cancellationToken)
        {
            Requires.NotNull(context, nameof(context));

            using var textView = await context.GetActiveTextViewAsync(cancellationToken);
            if (textView is null)
            {
                _logger.TraceInformation("No active text view; skipping timestamp insert.");
                return;
            }

            var timestamp = _formatter.FormatNow();
            var documentUri = textView.Document.Uri;
            var selectionLength = textView.Selection.Extent.Length;
            _logger.TraceInformation($"Inserting timestamp into {documentUri} (replacing {selectionLength} chars).");

            await Extensibility.Editor().EditAsync(
                batch =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    textView.Document
                        .AsEditable(batch)
                        .Replace(textView.Selection.Extent, timestamp);
                },
                cancellationToken);
        }
    }
}
