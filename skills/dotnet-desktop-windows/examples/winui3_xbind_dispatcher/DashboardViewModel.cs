// MIT License - Original .NET 8-10 WinUI 3 ViewModel using DispatcherQueue batching
// and C# 13/14 partial [ObservableProperty] (WUI3xxx compliant).
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Dispatching;

namespace Example.WinUi3XBindDispatcher;

internal sealed record JobSummary(string JobId, string Name, string State);

internal sealed partial class DashboardViewModel(
    DispatcherQueue dispatcherQueue,
    WindowStateStore stateStore) : ObservableObject
{
    public ObservableCollection<JobSummary> Jobs { get; } = [];

    [ObservableProperty]
    public partial string StatusText { get; set; } = "Idle";

    [ObservableProperty]
    public partial bool IsFilterOpen { get; set; }

    internal async Task InitializeAsync(CancellationToken ct)
    {
        DashboardPreferences prefs = await stateStore.LoadAsync(ct).ConfigureAwait(false);
        EnqueueUiUpdate(ct, () => IsFilterOpen = prefs.IsFilterOpen);
        await ReloadAsync(ct);
    }

    [RelayCommand]
    private async Task ReloadAsync(CancellationToken ct)
    {
        EnqueueUiUpdate(ct, () => StatusText = "Refreshing...");
        try
        {
            IReadOnlyList<JobSummary> snapshot = await Task.Run(() => FetchJobs(ct), ct).ConfigureAwait(false);
            await stateStore.SaveAsync(new DashboardPreferences(IsFilterOpen), ct).ConfigureAwait(false);

            EnqueueUiUpdate(ct, () =>
            {
                Jobs.Clear();
                foreach (JobSummary job in snapshot)
                {
                    Jobs.Add(job);
                }

                StatusText = $"Loaded {Jobs.Count} jobs.";
            });
        }
        catch (OperationCanceledException)
        {
            EnqueueUiUpdate(CancellationToken.None, () => StatusText = "Canceled.");
        }
    }

    private void EnqueueUiUpdate(CancellationToken ct, Action update)
    {
        if (ct.IsCancellationRequested)
        {
            return;
        }

        bool queued = dispatcherQueue.TryEnqueue(DispatcherQueuePriority.Normal, () =>
        {
            if (!ct.IsCancellationRequested)
            {
                update();
            }
        });

        if (!queued)
        {
            // Window dispatcher queue is shutting down; drop late update cleanly.
        }
    }

    private static IReadOnlyList<JobSummary> FetchJobs(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return
        [
            new JobSummary("JOB-1001", "Nightly Backup", "Healthy"),
            new JobSummary("JOB-1002", "Telemetry Rollup", "Running"),
            new JobSummary("JOB-1003", "Archive Cleanup", "Queued")
        ];
    }
}
