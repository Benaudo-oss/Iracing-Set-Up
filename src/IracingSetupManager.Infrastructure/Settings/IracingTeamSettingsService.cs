using IracingSetupManager.Infrastructure.Database;

namespace IracingSetupManager.Infrastructure.Settings;

public sealed class IracingTeamSettingsService(ISetupDbContextFactory contextFactory)
{
    private const string SettingKey = "Iracing.TeamName";

    public async Task<string?> GetNameAsync(CancellationToken cancellationToken = default)
    {
        var value = await ApplicationSettingStore.ReadAsync(contextFactory, SettingKey, cancellationToken);
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    public async Task SaveNameAsync(string teamName, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(teamName);
        var normalized = teamName.Trim();
        if (normalized.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ArgumentException("Le nom de la Team contient un caractère interdit.", nameof(teamName));

        await ApplicationSettingStore.SaveAsync(contextFactory, SettingKey, normalized, cancellationToken);
    }
}
