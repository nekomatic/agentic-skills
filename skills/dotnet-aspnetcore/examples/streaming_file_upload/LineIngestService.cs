using System.Threading.Channels;

namespace StreamingUploads;

internal sealed record IngestLine(string Text, DateTimeOffset ReceivedAtUtc);

internal interface ILineProcessor
{
    ValueTask ProcessAsync(IngestLine line, CancellationToken ct);
}

internal sealed class LineIngestWorker(
    ChannelReader<IngestLine> reader,
    IServiceScopeFactory scopeFactory,
    ILogger<LineIngestWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var line in reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var processor = scope.ServiceProvider.GetRequiredService<ILineProcessor>();
                await processor.ProcessAsync(line, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to process ingested line ({Length} chars).", line.Text.Length);
            }
        }
    }
}
