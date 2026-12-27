using System.Text.Json;
using IracingSetupManager.Infrastructure.Database;
using IracingSetupManager.Infrastructure.Settings;

namespace IracingSetupManager.Infrastructure.Files.Monitoring;

public sealed class MonitoredFolderSettingsService(
    ISetupDbContextFactory contextFactory,
    MonitoredFolderPolicy policy)
{
    private const string SettingKey = "MonitoredFolders";

    public async Task<IReadOnlyList<MonitoredFolder>> GetAsync(
        CancellationToken cancellationToken = default)
    {
        var json = await ApplicationSettingStore.ReadAsync(contextFactory, SettingKey, cancellationToken);

        if (!string.IsNullOrWhiteSpace(json))
        {
            var stored = JsonSerializer.Deserialize<List<MonitoredFolder>>(json) ?? [];
            return stored.Select(folder => folder with { Path = policy.Validate(folder) }).ToList();
        }

        var downloads = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Downloads");
        return [new MonitoredFolder(downloads, ImportFolderKind.Downloads)];
    }

    public async Task SaveAsync(
        IEnumerable<MonitoredFolder> folders,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(folders);
        var validated = folders
            .Select(folder => folder with { Path = policy.Validate(folder) })
            .DistinctBy(folder => folder.Path, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var json = JsonSerializer.Serialize(validated);

        await ApplicationSettingStore.SaveAsync(contextFactory, SettingKey, json, cancellationToken);
    }
}

