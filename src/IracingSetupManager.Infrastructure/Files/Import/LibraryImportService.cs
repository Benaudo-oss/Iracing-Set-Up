using IracingSetupManager.Core.Setups;
using IracingSetupManager.Infrastructure.Database;
using IracingSetupManager.Infrastructure.Database.Entities;

namespace IracingSetupManager.Infrastructure.Files.Import;

public sealed class LibraryImportService(
    ISetupRepository repository,
    Sha256Calculator sha256Calculator,
    IArchiveFileManager archiveFileManager,
    SetupMetadataAnalyzer metadataAnalyzer,
    ArchivePathBuilder archivePathBuilder,
    SecureZipExtractor zipExtractor,
    SecureRarExtractor rarExtractor)
{
    public async Task<IReadOnlyList<SetupImportResult>> ImportAsync(
        string sourcePath,
        string archiveRoot,
        SetupSourceKind sourceKind,
        SetupMetadata? metadataDefaults = null,
        CancellationToken cancellationToken = default,
        Func<SetupMetadata, bool>? metadataFilter = null,
        string? providerRoot = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);
        var extension = Path.GetExtension(sourcePath);
        var providerDirectory = sourceKind == SetupSourceKind.OfficialProviderApplication
            ? SetupMetadataAnalyzer.ReadProviderDirectory(sourcePath, providerRoot, metadataDefaults?.Provider) : null;

        if (extension.Equals(".sto", StringComparison.OrdinalIgnoreCase))
        {
            return [await ImportSetupAsync(
                sourcePath,
                archiveRoot,
                sourceKind,
                metadataDefaults,
                cancellationToken,
                metadataFilter: metadataFilter,
                providerDirectory: providerDirectory)];
        }

        if (!extension.Equals(".zip", StringComparison.OrdinalIgnoreCase) &&
            !extension.Equals(".rar", StringComparison.OrdinalIgnoreCase))
        {
            return [new SetupImportResult(sourcePath, SetupImportOutcome.Unsupported)];
        }

        var containsSetup = extension.Equals(".rar", StringComparison.OrdinalIgnoreCase)
            ? rarExtractor.ContainsSetup(sourcePath, cancellationToken, includeNestedArchives: true)
            : zipExtractor.ContainsSetup(sourcePath, cancellationToken, includeNestedArchives: true);
        if (!containsSetup) return [new SetupImportResult(sourcePath, SetupImportOutcome.Unsupported)];

        var temporaryRoot = Path.Combine(
            Path.GetTempPath(),
            "IracingSetupManager",
            "ZipImport",
            Guid.NewGuid().ToString("N"));

        try
        {
            var extractedFiles = extension.Equals(".rar", StringComparison.OrdinalIgnoreCase)
                ? await rarExtractor.ExtractAsync(sourcePath, temporaryRoot, cancellationToken, includeNestedArchives: true)
                : await zipExtractor.ExtractAsync(sourcePath, temporaryRoot, cancellationToken, includeNestedArchives: true);
            var results = new List<SetupImportResult>();
            var totalExtractedBytes = extractedFiles.Sum(path => new FileInfo(path).Length);
            var outerMetadata = metadataAnalyzer.Analyze(Path.GetFileName(sourcePath));
            // The outer bundle can hold several categories and cars: only its week can be shared.
            var outerContext = outerMetadata with { Car = "À identifier", Category = "À identifier" };

            foreach (var extractedFile in extractedFiles.Where(path =>
                         Path.GetExtension(path).Equals(".sto", StringComparison.OrdinalIgnoreCase)))
            {
                var result = await ImportSetupAsync(
                    extractedFile,
                    archiveRoot,
                    sourceKind,
                    metadataDefaults,
                    cancellationToken,
                    originalSourcePath: sourcePath,
                    metadataFilter: metadataFilter,
                    archiveContext: outerContext,
                    providerDirectory: providerDirectory);
                results.Add(result with { ArchiveEntryName = Path.GetRelativePath(temporaryRoot, extractedFile) });
            }

            // Only the outer archive can yield more archives. Inner extraction yields .sto files only.
            foreach (var nested in extractedFiles.Where(ArchiveImportEntry.IsArchive))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var nestedRoot = Path.Combine(temporaryRoot, Guid.NewGuid().ToString("N"));
                try
                {
                    var setups = Path.GetExtension(nested).Equals(".rar", StringComparison.OrdinalIgnoreCase)
                        ? await rarExtractor.ExtractAsync(nested, nestedRoot, cancellationToken)
                        : await zipExtractor.ExtractAsync(nested, nestedRoot, cancellationToken);
                    totalExtractedBytes += setups.Sum(path => new FileInfo(path).Length);
                    if (results.Count + setups.Count > 10_000 || totalExtractedBytes > 2L * 1024 * 1024 * 1024)
                        throw new InvalidDataException("Les archives imbriquées dépassent les limites d’import.");
                    var innerContext = metadataAnalyzer.Analyze(Path.GetFileName(nested), outerContext);
                    foreach (var setup in setups)
                    {
                        var result = await ImportSetupAsync(setup, archiveRoot, sourceKind, metadataDefaults,
                            cancellationToken, originalSourcePath: sourcePath, metadataFilter: metadataFilter,
                            archiveContext: innerContext, providerDirectory: providerDirectory);
                        results.Add(result with
                        {
                            ArchiveEntryName = Path.Combine(Path.GetRelativePath(temporaryRoot, nested),
                                Path.GetRelativePath(nestedRoot, setup))
                        });
                    }
                }
                finally { TryDeleteTemporaryDirectory(nestedRoot); }
            }

            return results.Count == 0
                ? [new SetupImportResult(sourcePath, SetupImportOutcome.Unsupported)]
                : results;
        }
        finally
        {
            TryDeleteTemporaryDirectory(temporaryRoot);
        }
    }

    public async Task<IReadOnlyList<SetupImportResult>> ImportExistingDirectoryAsync(
        string sourceDirectory,
        string archiveRoot,
        SetupSourceKind sourceKind,
        SetupMetadata? metadataDefaults = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceDirectory);
        var results = new List<SetupImportResult>();

        foreach (var file in Directory.EnumerateFiles(sourceDirectory, "*", SearchOption.AllDirectories)
                     .Where(path => IsSupported(Path.GetExtension(path))))
        {
            cancellationToken.ThrowIfCancellationRequested();
            results.AddRange(await ImportAsync(
                file,
                archiveRoot,
                sourceKind,
                metadataDefaults,
                cancellationToken));
        }

        return results;
    }

    private async Task<SetupImportResult> ImportSetupAsync(
        string setupPath,
        string archiveRoot,
        SetupSourceKind sourceKind,
        SetupMetadata? metadataDefaults,
        CancellationToken cancellationToken,
        string? originalSourcePath = null,
        Func<SetupMetadata, bool>? metadataFilter = null,
        SetupMetadata? archiveContext = null,
        SetupMetadataAnalyzer.ProviderDirectory? providerDirectory = null)
    {
        var metadata = metadataAnalyzer.Analyze(setupPath, metadataDefaults, archiveContext, providerDirectory);
        if (metadataFilter is not null && !metadataFilter(metadata))
        {
            return new SetupImportResult(originalSourcePath ?? setupPath, SetupImportOutcome.Filtered,
                Week: metadata.Week, WeekKind: metadata.EffectiveWeekKind,
                Message: string.IsNullOrWhiteSpace(metadata.Category) || metadata.Category == "À identifier"
                    ? "Catégorie non reconnue."
                    : $"Ignoré par les filtres (fournisseur : {metadata.Provider}, catégorie : {metadata.Category}).");
        }

        var sha256 = await sha256Calculator.CalculateAsync(setupPath, cancellationToken);
        var existing = await repository.FindBySha256Async(sha256, cancellationToken);
        if (existing is not null)
        {
            if (existing.Status == SetupStatus.FichierManquant && !File.Exists(existing.ArchivePath))
            {
                return await RestoreMissingSetupAsync(
                    existing,
                    setupPath,
                    archiveRoot,
                    sourceKind,
                    metadata,
                    cancellationToken,
                    originalSourcePath);
            }

            return new SetupImportResult(
                originalSourcePath ?? setupPath,
                SetupImportOutcome.Duplicate,
                existing.ArchivePath,
                sha256,
                SetupWeekPresentation.EffectiveKind(existing.Week, existing.WeekKind) == SetupWeekKind.Unknown
                    ? metadata.Week : existing.Week,
                SetupWeekPresentation.EffectiveKind(existing.Week, existing.WeekKind) == SetupWeekKind.Unknown
                    ? metadata.EffectiveWeekKind : existing.WeekKind);
        }

        var destinationDirectory = archivePathBuilder.BuildDirectory(archiveRoot, metadata);
        var archivePath = await archiveFileManager.CopyWithoutOverwriteAsync(
            setupPath,
            destinationDirectory,
            cancellationToken);
        var fileInfo = new FileInfo(setupPath);
        var importedSetup = new SetupEntity
        {
            Id = Guid.NewGuid(),
            OriginalFileName = fileInfo.Name,
            Provider = metadata.Provider,
            Category = metadata.Category,
            Car = metadata.Car,
            Track = metadata.Track,
            TrackConfiguration = metadata.TrackConfiguration,
            ProviderDirectoryFields = metadata.ProviderDirectoryFields,
            CarRecognitionConflict = metadata.CarRecognitionConflict,
            Season = metadata.Season,
            Week = metadata.Week,
            WeekKind = metadata.EffectiveWeekKind,
            SetupType = metadata.SetupType,
            SizeInBytes = fileInfo.Length,
            Sha256 = sha256,
            ArchivePath = archivePath,
            SourceKind = sourceKind,
            SourcePath = null,
            Status = SetupStatus.AVerifier,
            DownloadedAtUtc = new DateTimeOffset(fileInfo.LastWriteTimeUtc, TimeSpan.Zero)
        };
        await repository.AddAsync(importedSetup, cancellationToken);
        await repository.AddHistoryAsync(
            importedSetup.Id,
            importedSetup.OriginalFileName,
            "Import",
            cancellationToken);

        return new SetupImportResult(
            originalSourcePath ?? setupPath,
            SetupImportOutcome.Imported,
            archivePath,
            sha256,
            metadata.Week,
            metadata.EffectiveWeekKind);
    }

    private async Task<SetupImportResult> RestoreMissingSetupAsync(
        SetupEntity existing,
        string setupPath,
        string archiveRoot,
        SetupSourceKind sourceKind,
        SetupMetadata metadata,
        CancellationToken cancellationToken,
        string? originalSourcePath)
    {
        // A missing archive file does not invalidate metadata already saved for the same SHA-256.
        var knownCar = IsKnown(existing.Car) && IsKnown(existing.Category);
        var knownTrack = IsKnown(existing.Track);
        var knownWeek = SetupWeekPresentation.EffectiveKind(existing.Week, existing.WeekKind) != SetupWeekKind.Unknown;
        metadata = metadata with
        {
            Provider = IsKnown(existing.Provider) ? existing.Provider : metadata.Provider,
            Category = knownCar ? existing.Category : metadata.Category,
            Car = knownCar ? existing.Car : metadata.Car,
            Track = knownTrack ? existing.Track : metadata.Track,
            TrackConfiguration = knownTrack ? existing.TrackConfiguration : metadata.TrackConfiguration,
            Season = IsKnown(existing.Season) ? existing.Season : metadata.Season,
            Week = knownWeek ? existing.Week : metadata.Week,
            WeekKind = knownWeek ? existing.WeekKind : metadata.WeekKind,
            SetupType = IsKnown(existing.SetupType) ? existing.SetupType : metadata.SetupType,
            ProviderDirectoryFields = existing.ProviderDirectoryFields | metadata.ProviderDirectoryFields,
            CarRecognitionConflict = knownCar ? existing.CarRecognitionConflict : metadata.CarRecognitionConflict
        };
        var destinationDirectory = archivePathBuilder.BuildDirectory(archiveRoot, metadata);
        var archivePath = await archiveFileManager.CopyWithoutOverwriteAsync(
            setupPath,
            destinationDirectory,
            cancellationToken);
        var fileInfo = new FileInfo(setupPath);

        existing.OriginalFileName = fileInfo.Name;
        existing.Provider = metadata.Provider;
        existing.Category = metadata.Category;
        existing.Car = metadata.Car;
        existing.Track = metadata.Track;
        existing.TrackConfiguration = metadata.TrackConfiguration;
        existing.ProviderDirectoryFields = metadata.ProviderDirectoryFields;
        existing.CarRecognitionConflict = metadata.CarRecognitionConflict;
        existing.Season = metadata.Season;
        existing.Week = metadata.Week;
        existing.WeekKind = metadata.EffectiveWeekKind;
        existing.SetupType = metadata.SetupType;
        existing.SizeInBytes = fileInfo.Length;
        existing.ArchivePath = archivePath;
        existing.SourceKind = sourceKind;
        existing.SourcePath = null;
        existing.Status = SetupStatus.AVerifier;
        existing.DownloadedAtUtc = new DateTimeOffset(fileInfo.LastWriteTimeUtc, TimeSpan.Zero);
        await repository.UpdateAsync(existing, cancellationToken);
        await repository.AddHistoryAsync(
            existing.Id,
            existing.OriginalFileName,
            "Réimportation",
            cancellationToken);

        return new SetupImportResult(
            originalSourcePath ?? setupPath,
            SetupImportOutcome.Imported,
            archivePath,
            existing.Sha256,
            metadata.Week,
            metadata.EffectiveWeekKind);
    }

    private static bool IsKnown(string? value) =>
        !string.IsNullOrWhiteSpace(value) && !value.Equals("À identifier", StringComparison.OrdinalIgnoreCase);

    private static bool IsSupported(string extension) =>
        extension.Equals(".sto", StringComparison.OrdinalIgnoreCase) ||
        extension.Equals(".zip", StringComparison.OrdinalIgnoreCase) ||
        extension.Equals(".rar", StringComparison.OrdinalIgnoreCase);

    private static void TryDeleteTemporaryDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
