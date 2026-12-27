using IracingSetupManager.Infrastructure.Files.Import;
using IracingSetupManager.Core.Catalog;

namespace IracingSetupManager.Infrastructure.Settings;

public static class SynchronizationImportPolicy
{
    private const string Unknown = "À identifier";

    public static bool Allows(SynchronizationSelection selection, SetupMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(metadata);

        var provider = metadata.Provider;
        var providerAllowed = IsUnknown(provider) ||
            selection.Providers.Contains(provider, StringComparer.OrdinalIgnoreCase) ||
            (provider.Equals(SetupCatalog.PdsProviderName, StringComparison.OrdinalIgnoreCase) &&
             selection.Providers.Contains("PDS", StringComparer.OrdinalIgnoreCase));
        // A category filter must remain strict. Importing an unidentified category here can
        // make a later metadata refresh reveal a category that the user explicitly excluded.
        var categoryAllowed = selection.Categories.Contains(metadata.Category, StringComparer.OrdinalIgnoreCase);

        return providerAllowed && categoryAllowed;
    }

    private static bool IsUnknown(string value) =>
        string.IsNullOrWhiteSpace(value) || value.Equals(Unknown, StringComparison.OrdinalIgnoreCase);
}
