using System.Text.Json;
using IracingSetupManager.Core.Catalog;
using IracingSetupManager.Infrastructure.Database;

namespace IracingSetupManager.Infrastructure.Settings;

public sealed record SynchronizationSelection(IReadOnlyList<string> Providers, IReadOnlyList<string> Categories);

public sealed class SynchronizationSelectionSettingsService(ISetupDbContextFactory contextFactory)
{
    private const string SettingKey = "SynchronizationSelection";
    public static SynchronizationSelection Default { get; } = new(
        SetupCatalog.ProviderNames,
        SetupCatalog.Categories);

    public async Task<SynchronizationSelection> GetAsync(CancellationToken cancellationToken = default)
    {
        var value = await ApplicationSettingStore.ReadAsync(contextFactory, SettingKey, cancellationToken);
        if (value is null) return Default;
        try
        {
            var selection = JsonSerializer.Deserialize<SynchronizationSelection>(value);
            return selection is null ? Default : selection with { Providers = NormalizeProviders(selection.Providers) };
        }
        catch (JsonException)
        {
            return Default;
        }
    }

    public async Task SaveAsync(SynchronizationSelection selection, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(selection);
        var allowedCategories = Default.Categories.ToHashSet(StringComparer.Ordinal);
        var normalized = new SynchronizationSelection(
            NormalizeProviders(selection.Providers).Where(provider => Default.Providers.Contains(provider, StringComparer.Ordinal)).ToList(),
            selection.Categories.Where(allowedCategories.Contains).Distinct(StringComparer.Ordinal).ToList());
        var value = JsonSerializer.Serialize(normalized);

        await ApplicationSettingStore.SaveAsync(contextFactory, SettingKey, value, cancellationToken);
    }

    private static IReadOnlyList<string> NormalizeProviders(IReadOnlyList<string> providers) =>
        providers.Select(SetupCatalog.CanonicalizeProvider).Distinct(StringComparer.Ordinal).ToArray();
}
