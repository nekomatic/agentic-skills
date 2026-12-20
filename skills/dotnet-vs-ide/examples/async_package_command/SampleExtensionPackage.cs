using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Community.VisualStudio.Toolkit;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Task = System.Threading.Tasks.Task;

namespace Contoso.SummaryExtension
{
    [PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
    [InstalledProductRegistration("Summary Extension", "Minimal AsyncPackage command skeleton.", "1.0")]
    [Guid(PackageGuids.SummaryExtensionString)]
    [ProvideMenuResource("Menus.ctmenu", 1)]
    [ProvideService(typeof(SummaryStateService), IsAsyncQueryable = true)]
    [ProvideAutoLoad(VSConstants.UICONTEXT.SolutionExists_string, PackageAutoLoadFlags.BackgroundLoad)]
    public sealed class SampleExtensionPackage : ToolkitPackage
    {
        protected override async Task InitializeAsync(
            CancellationToken cancellationToken,
            IProgress<ServiceProgressData> progress)
        {
            // Register async services on the background thread first.
            AddService(
                typeof(SummaryStateService),
                (_, _, _) => Task.FromResult<object>(new SummaryStateService()),
                promote: false);

            // Switch to the main UI thread only for command registration.
            await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);
            await this.RegisterCommandsAsync();
        }
    }

    internal sealed class SummaryStateService
    {
        private long _invocationCount;

        public long IncrementCount() => Interlocked.Increment(ref _invocationCount);
    }

    internal static class PackageGuids
    {
        public const string SummaryExtensionString = "2a4d6f80-1b3c-4e5f-9a7b-0c2d4e6f8a10";
        public static readonly Guid SummaryExtension = new(SummaryExtensionString);
    }

    internal static class PackageIds
    {
        public const int SummaryGroup = 0x1010;
        public const int ShowSummaryCommand = 0x0100;
    }
}
