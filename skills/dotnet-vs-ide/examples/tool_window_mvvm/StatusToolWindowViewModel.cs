using System;
using System.Collections.ObjectModel;
using System.Threading;
using System.Windows.Input;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Threading;

namespace Contoso.StatusToolWindow
{
    internal sealed class StatusToolWindowViewModel : IDisposable
    {
        private readonly StatusMessenger _messenger;
        private readonly JoinableTaskFactory _jtf;
        private readonly CancellationToken _ct;
        private bool _disposed;

        public StatusToolWindowViewModel(
            string vsVersion,
            StatusMessenger messenger,
            JoinableTaskFactory jtf,
            CancellationToken cancellationToken)
        {
            HeaderText = $"Visual Studio {vsVersion}";
            _messenger = messenger ?? throw new ArgumentNullException(nameof(messenger));
            _jtf = jtf ?? throw new ArgumentNullException(nameof(jtf));
            _ct = cancellationToken;

            Entries = new ObservableCollection<string>();
            ClearCommand = new SimpleCommand(() => Entries.Clear());
            _messenger.StatusPosted += OnStatusPosted;
        }

        public string HeaderText { get; }

        public ObservableCollection<string> Entries { get; }

        public ICommand ClearCommand { get; }

        private void OnStatusPosted(object? sender, StatusMessage message)
        {
            _jtf.RunAsync(async () =>
            {
                await _jtf.SwitchToMainThreadAsync(_ct);
                if (!_disposed)
                {
                    Entries.Add($"[{message.Timestamp:HH:mm:ss}] {message.Text}");
                }
            }).FileAndForget("Contoso/StatusToolWindow/PostEntry");
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _messenger.StatusPosted -= OnStatusPosted;
        }

        private sealed class SimpleCommand : ICommand
        {
            private readonly Action _execute;

            public SimpleCommand(Action execute) => _execute = execute;

            public event EventHandler? CanExecuteChanged
            {
                add { }
                remove { }
            }

            public bool CanExecute(object? parameter) => true;

            public void Execute(object? parameter) => _execute();
        }
    }
}
