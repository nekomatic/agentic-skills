using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Community.VisualStudio.Toolkit;
using Microsoft.VisualStudio.Imaging;
using Microsoft.VisualStudio.Shell;

namespace Contoso.StatusToolWindow
{
    public sealed class StatusToolWindow : BaseToolWindow<StatusToolWindow>
    {
        public override string GetTitle(int toolWindowId) => "Build Status";

        public override Type PaneType => typeof(Pane);

        public override async Task<FrameworkElement> CreateAsync(
            int toolWindowId,
            CancellationToken cancellationToken)
        {
            var version = await VS.Shell.GetVsVersionAsync();
            var messenger = await Package.GetServiceAsync<StatusMessenger, StatusMessenger>();
            if (messenger is null)
            {
                throw new InvalidOperationException("StatusMessenger service is not registered.");
            }

            var viewModel = new StatusToolWindowViewModel(
                version?.ToString() ?? "unknown",
                messenger,
                Package.JoinableTaskFactory,
                cancellationToken);

            return new StatusToolWindowControl(viewModel);
        }

        [Guid("8f31c2e4-7a6b-4d5e-9c0f-1a2b3c4d5e70")]
        internal sealed class Pane : ToolkitToolWindowPane
        {
            public Pane()
            {
                BitmapImageMoniker = KnownMonikers.StatusInformation;
            }
        }
    }
}
