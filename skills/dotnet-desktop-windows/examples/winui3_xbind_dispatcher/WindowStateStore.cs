// MIT License - AOT-safe source-generated JSON state store (non-secret UI prefs only).
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Example.WinUi3XBindDispatcher;

internal sealed record DashboardPreferences(bool IsFilterOpen);

[JsonSerializable(typeof(DashboardPreferences))]
internal sealed partial class DashboardJsonContext : JsonSerializerContext;

internal sealed class WindowStateStore
{
    private readonly string _stateFilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ExampleDashboard",
        "preferences.json");

    internal async Task<DashboardPreferences> LoadAsync(CancellationToken ct)
    {
        if (!File.Exists(_stateFilePath))
        {
            return new DashboardPreferences(IsFilterOpen: false);
        }

        await using FileStream stream = File.OpenRead(_stateFilePath);
        DashboardPreferences? loaded = await JsonSerializer.DeserializeAsync(
            stream,
            DashboardJsonContext.Default.DashboardPreferences,
            ct).ConfigureAwait(false);

        return loaded ?? new DashboardPreferences(IsFilterOpen: false);
    }

    internal async Task SaveAsync(DashboardPreferences preferences, CancellationToken ct)
    {
        string? directory = Path.GetDirectoryName(_stateFilePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await using FileStream stream = File.Create(_stateFilePath);
        await JsonSerializer.SerializeAsync(
            stream,
            preferences,
            DashboardJsonContext.Default.DashboardPreferences,
            ct).ConfigureAwait(false);
    }
}
