using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Controls.Hosting;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.LifecycleEvents;
using Microsoft.Maui.Storage;

namespace CrossPlatformDesktop.MauiHybrid;

internal interface IStatusApi
{
    Task<BridgeOutcome<string>> GetHealthAsync(CancellationToken ct);
}

internal sealed class StatusApiClient(HttpClient http) : IStatusApi
{
    public async Task<BridgeOutcome<string>> GetHealthAsync(CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync("/v1/health", ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return new BridgeOutcome<string>.Rejected($"HTTP {(int)response.StatusCode}");
            }

            string payload = await response.Content
                .ReadFromJsonAsync<string>(ct)
                .ConfigureAwait(false) ?? "ok";
            return new BridgeOutcome<string>.Ok(payload);
        }
        catch (HttpRequestException)
        {
            return new BridgeOutcome<string>.Rejected("Network unavailable.");
        }
    }
}

internal interface IPlatformTrayService : IDisposable
{
    void SetTooltip(string text);
}

internal sealed class NoOpTrayService : IPlatformTrayService
{
    public void SetTooltip(string text) { }
    public void Dispose() { }
}

internal static class MauiProgram
{
    internal static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        var hostConfig = HybridHostConfig.CreateDefault(FileSystem.AppDataDirectory);

        builder.Services.AddMauiBlazorWebView();
#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
#endif

        builder.Services.AddSingleton(hostConfig);
        builder.Services.AddSingleton<ISecureStorage>(SecureStorage.Default);
        builder.Services.AddScoped<BridgeService>();

        // Register typed HttpClient once (never precede with AddSingleton).
        builder.Services.AddHttpClient<IStatusApi, StatusApiClient>(client =>
        {
            client.BaseAddress = hostConfig.ApiBaseAddress;
            client.Timeout = TimeSpan.FromSeconds(15);
        });

        builder.ConfigureLifecycleEvents(events =>
        {
#if WINDOWS
            events.AddWindows(windows => windows
                .OnWindowCreated(window =>
                {
                    window.ExtendsContentIntoTitleBar = true;
                }));
#endif
        });

#if WINDOWS || MACCATALYST
        builder.Services.AddSingleton<IPlatformTrayService, NoOpTrayService>();
#endif

        return builder.Build();
    }
}
