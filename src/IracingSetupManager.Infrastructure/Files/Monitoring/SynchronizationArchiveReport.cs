using IracingSetupManager.Infrastructure.Files.Import;

namespace IracingSetupManager.Infrastructure.Files.Monitoring;

public sealed record SynchronizationArchiveReport(
    int Imported, int Duplicates, int Filtered, int Unsupported,
    IReadOnlyList<string> Weeks, IReadOnlyList<string> FilteredEntries)
{
    public string Summary => $"{Imported} importé(s) · {Duplicates} doublon(s) · {Filtered} filtré(s)"
        + (Unsupported == 0 ? "" : $" · {Unsupported} non pris en charge");

    public SynchronizationFileState State =>
        Imported == 0 && Filtered == 0 && Unsupported == 0 ? SynchronizationFileState.Duplicate
        : Imported == 0 && Duplicates == 0 && Unsupported == 0 ? SynchronizationFileState.Filtered
        : Duplicates == 0 && Filtered == 0 && Unsupported == 0 ? SynchronizationFileState.Imported
        : SynchronizationFileState.ArchiveProcessed;

    public static SynchronizationArchiveReport? From(IReadOnlyList<SetupImportResult> results)
    {
        if (results.Count == 0 || !results.Any(result => result.ArchiveEntryName is not null)) return null;

        return new(
            results.Count(result => result.Outcome == SetupImportOutcome.Imported),
            results.Count(result => result.Outcome == SetupImportOutcome.Duplicate),
            results.Count(result => result.Outcome == SetupImportOutcome.Filtered),
            results.Count(result => result.Outcome == SetupImportOutcome.Unsupported),
            results.Select(result => result.WeekDisplay).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            results.Where(result => result.Outcome == SetupImportOutcome.Filtered)
                .Select(result => $"{result.ArchiveEntryName ?? Path.GetFileName(result.SourcePath)} — {result.Message ?? "Ignoré par les filtres."}")
                .ToArray());
    }
}
