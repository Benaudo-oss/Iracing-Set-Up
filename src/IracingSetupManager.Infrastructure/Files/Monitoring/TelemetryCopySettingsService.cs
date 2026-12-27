using IracingSetupManager.Infrastructure.Database;
using IracingSetupManager.Infrastructure.Settings;
using IracingSetupManager.Infrastructure.Files.Import;
using System.Text.Json;

namespace IracingSetupManager.Infrastructure.Files.Monitoring;

public sealed class TelemetryCopySettingsService(ISetupDbContextFactory contextFactory)
{
    private const string SettingKey = "TelemetryCopyEnabled";

    public async Task<TelemetryCompletion?> ReadCompletionAsync(MonitoredFileSnapshot snapshot, CancellationToken cancellationToken)
    {
        var value = await ApplicationSettingStore.ReadAsync(contextFactory, CompletionKey(snapshot), cancellationToken);
        if (value is null) return null;
        try
        {
            var saved = JsonSerializer.Deserialize<StoredCompletion>(value);
            return saved is not null && saved.Length == snapshot.Length && saved.LastWriteTimeUtcTicks == snapshot.LastWriteTimeUtcTicks
                ? saved.Fields : null;
        }
        catch (JsonException) { return null; }
    }

    public Task SaveCompletionAsync(MonitoredFileSnapshot snapshot, TelemetryCompletion fields, CancellationToken cancellationToken)
    {
        var value = JsonSerializer.Serialize(new StoredCompletion(snapshot.Length, snapshot.LastWriteTimeUtcTicks, fields));
        return ApplicationSettingStore.SaveAsync(contextFactory, CompletionKey(snapshot), value, cancellationToken);
    }

    private static string CompletionKey(MonitoredFileSnapshot snapshot) =>
        "TelemetryCompletion:" + MonitoredFileStateStore.CreatePathKey(snapshot.FullPath);

    private sealed record StoredCompletion(long Length, long LastWriteTimeUtcTicks, TelemetryCompletion Fields);

    public Task<bool> IsEnabledAsync(CancellationToken cancellationToken = default) =>
        ApplicationSettingStore.ReadBooleanAsync(contextFactory, SettingKey, defaultValue: false, cancellationToken);

    public Task SaveAsync(bool enabled, CancellationToken cancellationToken = default) =>
        ApplicationSettingStore.SaveAsync(contextFactory, SettingKey, enabled.ToString(), cancellationToken);
}
