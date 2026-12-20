// MIT License - Original .NET 9/10 WinForms entry point with Dark Mode and PerMonitorV2.
// Note: Application.SetColorMode emits experimental WFO5001 on .NET 9.
using System.Windows.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Example.WinFormsDpiAsync;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.SetColorMode(SystemColorMode.Dark);

        using IHost host = Host.CreateDefaultBuilder()
            .ConfigureServices(static services =>
            {
                services.AddSingleton<IReportService, ReportService>();
                services.AddSingleton<MainForm>();
            })
            .Build();

        host.Start();
        try
        {
            Application.Run(host.Services.GetRequiredService<MainForm>());
        }
        finally
        {
            // Stop host only after the WinForms message pump has exited.
            host.StopAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
        }
    }
}
