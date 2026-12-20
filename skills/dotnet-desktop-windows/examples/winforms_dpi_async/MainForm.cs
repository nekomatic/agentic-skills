// MIT License - Original .NET 9/10 WinForms Form demonstrating InvokeAsync,
// ShowDialogAsync (WFO5002 on .NET 9), and TaskDialog with safe default.
using System.Windows.Forms;

namespace Example.WinFormsDpiAsync;

internal sealed partial class MainForm : Form
{
    private readonly IReportService _reportService;
    private readonly CancellationTokenSource _lifetimeCts = new();
    private readonly Button _runButton;
    private readonly Button _resetButton;
    private readonly Label _statusLabel;

    internal MainForm(IReportService reportService)
    {
        _reportService = reportService;
        Text = "Operations Console";
        Width = 640;
        Height = 360;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            ColumnCount = 2,
            RowCount = 2
        };

        _runButton = new Button
        {
            Name = "RunReportButton",
            Text = "Generate Report",
            AccessibleName = "Generate summary report",
            AutoSize = true
        };
        _runButton.Click += OnRunClick;

        _resetButton = new Button
        {
            Name = "ResetCacheButton",
            Text = "Reset Cache",
            AccessibleName = "Reset local report cache",
            AutoSize = true
        };
        _resetButton.Click += OnResetClick;

        _statusLabel = new Label
        {
            Name = "StatusLabel",
            Text = "Ready",
            AutoSize = true,
            Dock = DockStyle.Fill
        };

        layout.Controls.Add(_runButton, 0, 0);
        layout.Controls.Add(_resetButton, 1, 0);
        layout.Controls.Add(_statusLabel, 0, 1);
        layout.SetColumnSpan(_statusLabel, 2);
        Controls.Add(layout);
    }

    private async void OnRunClick(object? sender, EventArgs e)
    {
        _runButton.Enabled = false;
        try
        {
            await UpdateStatusAsync("Generating...", _lifetimeCts.Token);
            ReportSummary summary = await _reportService.GenerateAsync(_lifetimeCts.Token);
            await UpdateStatusAsync($"Completed: {summary.LineCount} lines ({summary.Title})", _lifetimeCts.Token);
            await ShowPreviewDialogAsync(summary, _lifetimeCts.Token);
        }
        catch (OperationCanceledException)
        {
            await UpdateStatusAsync("Canceled.", CancellationToken.None);
        }
        catch (Exception ex)
        {
            await UpdateStatusAsync($"Error: {ex.Message}", CancellationToken.None);
        }
        finally
        {
            if (!_runButton.IsDisposed)
            {
                _runButton.Enabled = true;
            }
        }
    }

    private void OnResetClick(object? sender, EventArgs e)
    {
        var cancelButton = TaskDialogButton.Cancel;
        var resetButton = new TaskDialogButton("Reset Cache");

        var page = new TaskDialogPage
        {
            Caption = "Confirm Reset",
            Heading = "Clear local report cache?",
            Text = "Cached summaries will be removed and regenerated on demand.",
            Icon = TaskDialogIcon.Warning,
            DefaultButton = cancelButton,
            Buttons = { cancelButton, resetButton }
        };

        if (ReferenceEquals(TaskDialog.ShowDialog(this, page), resetButton))
        {
            _statusLabel.Text = "Cache cleared.";
        }
    }

    private async ValueTask UpdateStatusAsync(string text, CancellationToken ct)
    {
        if (_statusLabel.IsDisposed || !_statusLabel.IsHandleCreated)
        {
            return;
        }

        await _statusLabel.InvokeAsync(() =>
        {
            if (!_statusLabel.IsDisposed)
            {
                _statusLabel.Text = text;
            }
        }, ct).ConfigureAwait(false);
    }

    private async Task ShowPreviewDialogAsync(ReportSummary summary, CancellationToken ct)
    {
        using var dialog = new Form
        {
            Text = summary.Title,
            Width = 360,
            Height = 160,
            StartPosition = FormStartPosition.CenterParent
        };

        dialog.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            Text = $"Generated {summary.LineCount} lines at {summary.CreatedAt:HH:mm:ss}."
        });

        await dialog.ShowDialogAsync(this).WaitAsync(ct);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _runButton.Click -= OnRunClick;
        _resetButton.Click -= OnResetClick;
        _lifetimeCts.Cancel();
        _lifetimeCts.Dispose();
        base.OnFormClosing(e);
    }
}
