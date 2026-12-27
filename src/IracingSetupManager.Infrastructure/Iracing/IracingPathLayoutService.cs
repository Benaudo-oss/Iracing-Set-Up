using System.Text.Json;
using IracingSetupManager.Infrastructure.Database;
using IracingSetupManager.Infrastructure.Settings;

namespace IracingSetupManager.Infrastructure.Iracing;

public sealed class IracingPathLayoutService(ISetupDbContextFactory contextFactory)
{
    private const string SettingKey = "Iracing.CopyPathLayout";
    public static IReadOnlyList<string> DefaultLayout { get; } = ["Season", "Track", "Provider", "Week"];
    public static IReadOnlySet<string> AllowedElements { get; } = new HashSet<string>(DefaultLayout, StringComparer.Ordinal);

    public async Task<IReadOnlyList<string>> GetAsync(CancellationToken cancellationToken = default)
    {
        var json = await ApplicationSettingStore.ReadAsync(contextFactory, SettingKey, cancellationToken);
        if (string.IsNullOrWhiteSpace(json)) return DefaultLayout;

        try
        {
            var layout = JsonSerializer.Deserialize<string[]>(json);
            if (IsValid(layout)) return layout!;
            if (IsLegacyLayout(layout))
            {
                var upgraded = layout!.ToList();
                upgraded.Insert(upgraded.IndexOf("Season") + 1, "Track");
                return upgraded;
            }
            return DefaultLayout;
        }
        catch (JsonException)
        {
            return DefaultLayout;
        }
    }

    public async Task SaveAsync(IReadOnlyCollection<string> layout, CancellationToken cancellationToken = default)
    {
        if (!IsValid(layout))
            throw new ArgumentException("L’arborescence doit contenir une seule fois Saison, Circuit, Fournisseur et Week.", nameof(layout));

        await ApplicationSettingStore.SaveAsync(contextFactory, SettingKey, JsonSerializer.Serialize(layout), cancellationToken);
    }

    private static bool IsValid(IReadOnlyCollection<string>? layout) =>
        layout is not null && layout.Count == AllowedElements.Count && layout.Distinct(StringComparer.Ordinal).Count() == AllowedElements.Count && layout.All(AllowedElements.Contains);

    private static bool IsLegacyLayout(IReadOnlyCollection<string>? layout) =>
        layout is not null && layout.Count == 3 &&
        layout.ToHashSet(StringComparer.Ordinal).SetEquals(["Season", "Provider", "Week"]);
}
