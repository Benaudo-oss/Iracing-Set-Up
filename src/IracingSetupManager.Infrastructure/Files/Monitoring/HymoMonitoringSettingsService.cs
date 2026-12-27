using IracingSetupManager.Infrastructure.Database;
using IracingSetupManager.Infrastructure.Settings;

namespace IracingSetupManager.Infrastructure.Files.Monitoring;

public sealed class HymoMonitoringSettingsService(ISetupDbContextFactory contextFactory)
{
    private const string SettingKey = "HymoTrackTitanMonitoringEnabled";

    public Task<bool> IsEnabledAsync(CancellationToken cancellationToken = default) =>
        ApplicationSettingStore.ReadBooleanAsync(contextFactory, SettingKey, defaultValue: true, cancellationToken);

    public Task SaveAsync(bool enabled, CancellationToken cancellationToken = default) =>
        ApplicationSettingStore.SaveAsync(contextFactory, SettingKey, enabled.ToString(), cancellationToken);
}
