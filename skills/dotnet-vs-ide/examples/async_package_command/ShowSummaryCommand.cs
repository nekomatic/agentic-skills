using System;
using System.Threading.Tasks;
using Community.VisualStudio.Toolkit;
using Microsoft.VisualStudio.Shell;

namespace Contoso.SummaryExtension
{
    [Command(PackageIds.ShowSummaryCommand)]
    internal sealed class ShowSummaryCommand : BaseCommand<ShowSummaryCommand>
    {
        protected override async Task ExecuteAsync(OleMenuCmdEventArgs e)
        {
            var state = await Package.GetServiceAsync<SummaryStateService, SummaryStateService>();
            if (state is null)
            {
                await VS.StatusBar.ShowMessageAsync("Summary service unavailable.");
                return;
            }

            long count = state.IncrementCount();
            await Package.JoinableTaskFactory.SwitchToMainThreadAsync(Package.DisposalToken);
            await VS.StatusBar.ShowMessageAsync($"Summary invoked {count} time(s).");
        }

        protected override void BeforeQueryStatus(EventArgs e)
        {
            // Keep BeforeQueryStatus fast and strictly in-memory on the UI thread.
            Command.Visible = true;
            Command.Enabled = true;
        }
    }
}
