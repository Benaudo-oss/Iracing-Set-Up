using IracingSetupManager.Infrastructure.Database;
using IracingSetupManager.Infrastructure.Settings;

namespace IracingSetupManager.Infrastructure.Files.Monitoring;

public sealed class AutomaticMonitoringSettingsService(ISetupDbContextFactory contextFactory)
{
    // The original key could be saved as enabled by the former opt-out default.
    // A new key makes the corrected behavior opt-in once, then persists normally.
    private const string SettingKey = "AutomaticMonitoringEnabledV2";

    public Task<bool> IsEnabledAsync(CancellationToken cancellationToken = default) =>
        ApplicationSettingStore.ReadBooleanAsync(contextFactory, SettingKey, defaultValue: false, cancellationToken);

    public Task SaveAsync(bool enabled, CancellationToken cancellationToken = default) =>
        ApplicationSettingStore.SaveAsync(contextFactory, SettingKey, enabled.ToString(), cancellationToken);
}
