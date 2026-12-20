using System;
using System.Windows.Controls;

namespace Contoso.StatusToolWindow
{
    public sealed partial class StatusToolWindowControl : UserControl, IDisposable
    {
        private readonly StatusToolWindowViewModel _viewModel;
        private bool _disposed;

        internal StatusToolWindowControl(StatusToolWindowViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
            DataContext = _viewModel;
            Unloaded += OnUnloaded;
        }

        private void OnUnloaded(object sender, System.Windows.RoutedEventArgs e)
        {
            Dispose();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Unloaded -= OnUnloaded;
            _viewModel.Dispose();
        }
    }
}
