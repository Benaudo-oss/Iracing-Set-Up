using System.IO.Compression;
using IracingSetupManager.Core.Setups;
using IracingSetupManager.Infrastructure.Database;
using IracingSetupManager.Infrastructure.Database.Entities;
using IracingSetupManager.Infrastructure.Files;
using IracingSetupManager.Infrastructure.Files.Import;
using IracingSetupManager.Infrastructure.Files.Monitoring;
using Xunit;

namespace IracingSetupManager.Core.Tests;

public sealed class LocalLibraryTests
{
    [Fact]
    public async Task ImportsWithoutRenamingMovingOrDeletingSource()
    {
        await using var environment = await LibraryTestEnvironment.CreateAsync();
        var source = Path.Combine(environment.SourcePath, "HYMO_2026S3_GT3_Race.sto");
        await File.WriteAllTextAsync(source, "setup-content");

        var result = Assert.Single(await environment.Service.ImportAsync(
            source,
            environment.ArchivePath,
            SetupSourceKind.DownloadsFolder,
            new SetupMetadata("HYMO", "GT3", "Porsche 911 GT3 R", "Spa", "Grand Prix", "2026 S3", "Race")));

        Assert.Equal(SetupImportOutcome.Imported, result.Outcome);
        Assert.True(File.Exists(source));
        Assert.NotNull(result.ArchivePath);
        Assert.Equal(Path.GetFileName(source), Path.GetFileName(result.ArchivePath));
        Assert.Contains(Path.Combine("2026_S3", "Week inconnue", "Spa", "porsche911rgt3", "HYMO"), result.ArchivePath);
    }

    [Theory]
    [InlineData("nom totalement libre.STO")]
    [InlineData("HYMO_GTS_26S12_M4GT3_LeMans_ER.sto")]
    [InlineData("123456789.sto")]
    public async Task ImportsEveryStoFileRegardlessOfItsName(string fileName)
    {
        await using var environment = await LibraryTestEnvironment.CreateAsync();
        var source = Path.Combine(environment.SourcePath, fileName);
        await File.WriteAllTextAsync(source, $"content-{fileName}");

        var result = Assert.Single(await environment.Service.ImportAsync(
            source,
            environment.ArchivePath,
            SetupSourceKind.DownloadsFolder));
        var setup = Assert.Single(await new SetupQueryService(environment.Factory).GetAllAsync());

        Assert.Equal(SetupImportOutcome.Imported, result.Outcome);
        Assert.Equal(fileName, setup.OriginalFileName);
        Assert.Equal(SetupStatus.AVerifier, setup.Status);
        Assert.True(File.Exists(result.ArchivePath));
        Assert.True(File.Exists(source));
    }

    [Fact]
    public async Task IdenticalContentIsDetectedAsDuplicate()
    {
        await using var environment = await LibraryTestEnvironment.CreateAsync();
        var first = Path.Combine(environment.SourcePath, "first.sto");
        var second = Path.Combine(environment.SourcePath, "second.sto");
        await File.WriteAllTextAsync(first, "identical");
        await File.WriteAllTextAsync(second, "identical");
        var metadata = new SetupMetadata("GO Setups", "GTP", "Porsche 963", "Daytona", null, "2026 S3", "Race");

        await environment.Service.ImportAsync(first, environment.ArchivePath, SetupSourceKind.DownloadsFolder, metadata);
        var duplicate = Assert.Single(await environment.Service.ImportAsync(
            second,
            environment.ArchivePath,
            SetupSourceKind.DownloadsFolder,
            metadata));

        Assert.Equal(SetupImportOutcome.Duplicate, duplicate.Outcome);
        Assert.True(File.Exists(second));
    }

    [Fact]
    public async Task ReimportRestoresMissingSetupAndReturnsItToReview()
    {
        await using var environment = await LibraryTestEnvironment.CreateAsync();
        var source = Path.Combine(environment.SourcePath, "HYMO_26S3_ARX06_Fuji_WR.sto");
        await File.WriteAllTextAsync(source, "restorable-content");
        var first = Assert.Single(await environment.Service.ImportAsync(
            source,
            environment.ArchivePath,
            SetupSourceKind.DownloadsFolder));
        File.Delete(first.ArchivePath!);
        await new SetupLibraryIntegrityService(environment.Factory).MarkMissingFilesAsync();

        var restored = Assert.Single(await environment.Service.ImportAsync(
            source,
            environment.ArchivePath,
            SetupSourceKind.DownloadsFolder));
        var setup = Assert.Single(await new SetupQueryService(environment.Factory).GetToReviewAsync());

        Assert.Equal(SetupImportOutcome.Imported, restored.Outcome);
        Assert.Equal(SetupStatus.AVerifier, setup.Status);
        Assert.True(File.Exists(setup.ArchivePath));
    }

    [Fact]
    public async Task ConfiguredProviderDirectoryWinsAndPreservesExplicitCarDisagreementForReview()
    {
        await using var environment = await LibraryTestEnvironment.CreateAsync();
        var root = Path.Combine(environment.SourcePath, "Grid and Go");
        var folder = Directory.CreateDirectory(Path.Combine(root, "Nürburgring Combined", "Porsche 911 Cup (992.2)"));
        var source = Path.Combine(folder.FullName, "VRS_27S1_W01_M4GT3_Spa_R.sto");
        await File.WriteAllTextAsync(source, "provider setup");
        var defaults = new SetupMetadata("Grid & Go", "À identifier", "À identifier", "À identifier", null, null, "À identifier");

        var result = Assert.Single(await environment.Service.ImportAsync(source, environment.ArchivePath,
            SetupSourceKind.OfficialProviderApplication, defaults, providerRoot: root));
        Assert.Equal(SetupImportOutcome.Imported, result.Outcome);
        await new SetupMetadataRefreshService(environment.Factory, new SetupMetadataAnalyzer()).RefreshAsync();
        var query = new SetupQueryService(environment.Factory);
        var setup = Assert.Single(await query.GetToReviewAsync());
        Assert.Equal("Grid & Go", setup.Provider);
        Assert.Equal("PCUP", setup.Category);
        Assert.Equal("Porsche 911 Cup (992.2)", setup.Car);
        Assert.Equal("Nürburgring Combined", setup.Track);
        Assert.Equal("Combined", setup.TrackConfiguration);
        Assert.Equal("2027 S1", setup.Season);
        Assert.Equal(1, setup.Week);
        Assert.Contains("BMW M4 GT3", setup.CarRecognitionConflict);
        Assert.Contains("Porsche 911 Cup (992.2)", setup.CarRecognitionConflict);
        Assert.Contains(Path.Combine("Nürburgring Combined", "porsche9922cup", "Grid & Go"), result.ArchivePath);
        Assert.Single((await query.GetPageAsync(new SetupPageRequest(0, 10, Identification: "À identifier"))).Items);
        Assert.Empty((await query.GetPageAsync(new SetupPageRequest(0, 10, Identification: "Identifiés"))).Items);

        await using (var context = environment.Factory.Create())
        {
            context.ApplicationSettings.Add(new ApplicationSettingEntity
            {
                Key = "ArchivePath", Value = environment.ArchivePath, UpdatedAtUtc = DateTimeOffset.UtcNow
            });
            await context.SaveChangesAsync();
        }
        var correction = new SetupCorrectionService(environment.Factory, new ArchivePathBuilder(),
            new RecognitionAliasService(environment.Factory));
        await correction.CorrectManyAsync([setup.Id], new SetupBatchCorrection(Week: 2, WeekKind: SetupWeekKind.Numeric));
        Assert.NotNull(Assert.Single(await query.GetToReviewAsync()).CarRecognitionConflict);
        await correction.CorrectAsync(setup.Id, new SetupCorrection(
            "Grid & Go", "GT3", "Ford Mustang GT3", "Road America", null, "2027 S1", "Race"));
        await new SetupMetadataRefreshService(environment.Factory, new SetupMetadataAnalyzer()).RefreshAsync();
        var corrected = Assert.Single(await query.GetToReviewAsync());
        Assert.Equal("Ford Mustang GT3", corrected.Car);
        Assert.Equal("Road America", corrected.Track);
        Assert.Null(corrected.CarRecognitionConflict);
    }

    [Theory]
    [InlineData(SetupSourceKind.DownloadsFolder, true, "VRS", "Circuit de Spa-Francorchamps")]
    [InlineData(SetupSourceKind.OfficialProviderApplication, false, "VRS", "Circuit de Spa-Francorchamps")]
    [InlineData(SetupSourceKind.OfficialProviderApplication, true, "Grid & Go", "Nürburgring Combined")]
    public async Task UntrustedDirectoriesAreNotAuthoritativeAndMissingCarFallsBackToFileName(
        SetupSourceKind sourceKind, bool withinConfiguredRoot, string provider, string track)
    {
        await using var environment = await LibraryTestEnvironment.CreateAsync();
        var root = Path.Combine(environment.SourcePath, "Grid and Go");
        var actualRoot = withinConfiguredRoot ? root : root + "2";
        var folder = Directory.CreateDirectory(Path.Combine(actualRoot, "Nürburgring Combined", "Misc"));
        var source = Path.Combine(folder.FullName, "VRS_Spa_M4GT3_R.sto");
        await File.WriteAllTextAsync(source, "provider setup");
        var defaults = new SetupMetadata("Grid & Go", "À identifier", "À identifier", "À identifier", null, null, "À identifier");

        await environment.Service.ImportAsync(source, environment.ArchivePath, sourceKind, defaults, providerRoot: root);
        var setup = Assert.Single(await new SetupQueryService(environment.Factory).GetToReviewAsync());
        Assert.Equal(provider, setup.Provider);
        Assert.Equal(track, setup.Track);
        Assert.Equal("BMW M4 GT3", setup.Car);
        Assert.Null(setup.CarRecognitionConflict);
    }

    [Fact]
    public async Task ExistingArchiveIsMovedSoProviderIsTheLastFolder()
    {
        await using var environment = await LibraryTestEnvironment.CreateAsync();
        var oldDirectory = Directory.CreateDirectory(Path.Combine(
            environment.ArchivePath, "2026 S3", "Le Mans", "BMW M4 GT3", "VRS", "Race V2")).FullName;
        var oldPath = Path.Combine(oldDirectory, "VRS_26S3PG_M4GT3_LeMans_R1_V2.sto");
        await File.WriteAllTextAsync(oldPath, "archive-to-move");
        var hash = await new Sha256Calculator().CalculateAsync(oldPath);
        await new SetupRepository(environment.Factory).AddAsync(new IracingSetupManager.Infrastructure.Database.Entities.SetupEntity
        {
            Id = Guid.NewGuid(), OriginalFileName = Path.GetFileName(oldPath), Provider = "VRS", Category = "GT3",
            Car = "BMW M4 GT3", Track = "Le Mans", Season = "2026 S3", SetupType = "Race V2",
            SizeInBytes = new FileInfo(oldPath).Length, Sha256 = hash, ArchivePath = oldPath,
            Status = SetupStatus.AVerifier, DownloadedAtUtc = DateTimeOffset.UtcNow
        });

        var service = new ArchiveReorganizationService(
            environment.Factory,
            new ArchivePathBuilder(),
            new Sha256Calculator());
        var preview = await service.PreviewAsync(environment.ArchivePath);
        var moved = await service.ReorganizeAsync(environment.ArchivePath);
        var setup = Assert.Single(await new SetupQueryService(environment.Factory).GetAllAsync());

        Assert.Equal(1, preview.FilesToMove);
        Assert.Equal(1, preview.MetadataToNormalize);
        Assert.Equal(0, preview.MissingFiles);
        Assert.Equal(1, moved);
        Assert.False(File.Exists(oldPath));
        Assert.False(Directory.Exists(oldDirectory));
        Assert.Equal(Path.Combine(environment.ArchivePath, "2026_S3", "Week inconnue", "Circuit des 24 Heures du Mans", "bmwm4gt3", "VRS", Path.GetFileName(oldPath)), setup.ArchivePath);
        Assert.Equal("Circuit des 24 Heures du Mans", setup.Track);
        Assert.True(File.Exists(setup.ArchivePath));
    }

    [Fact]
    public async Task SameNameWithDifferentContentUsesConflictFolder()
    {
        await using var environment = await LibraryTestEnvironment.CreateAsync();
        var folderOne = Directory.CreateDirectory(Path.Combine(environment.SourcePath, "one")).FullName;
        var folderTwo = Directory.CreateDirectory(Path.Combine(environment.SourcePath, "two")).FullName;
        var first = Path.Combine(folderOne, "race.sto");
        var second = Path.Combine(folderTwo, "race.sto");
        await File.WriteAllTextAsync(first, "content-one");
        await File.WriteAllTextAsync(second, "content-two");
        var metadata = new SetupMetadata("Grid & Go", "GT3", "Ferrari 296", "Monza", null, "2026 S3", "Race");

        var firstResult = Assert.Single(await environment.Service.ImportAsync(first, environment.ArchivePath, SetupSourceKind.DownloadsFolder, metadata));
        var secondResult = Assert.Single(await environment.Service.ImportAsync(second, environment.ArchivePath, SetupSourceKind.DownloadsFolder, metadata));

        Assert.NotEqual(firstResult.ArchivePath, secondResult.ArchivePath);
        Assert.Contains("Conflits", secondResult.ArchivePath);
        Assert.Equal("race.sto", Path.GetFileName(secondResult.ArchivePath));
        Assert.True(File.Exists(first));
        Assert.True(File.Exists(second));
    }

    [Fact]
    public async Task RejectsZipPathTraversal()
    {
        await using var environment = await LibraryTestEnvironment.CreateAsync();
        var zipPath = Path.Combine(environment.SourcePath, "unsafe.zip");
        using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            var entry = archive.CreateEntry("../outside.sto");
            await using var writer = new StreamWriter(entry.Open());
            await writer.WriteAsync("unsafe");
        }

        await Assert.ThrowsAsync<InvalidDataException>(() => environment.Service.ImportAsync(
            zipPath,
            environment.ArchivePath,
            SetupSourceKind.DownloadsFolder));
        Assert.True(File.Exists(zipPath));
    }

    [Fact]
    public async Task SafelyExtractsAndImportsZipSetups()
    {
        await using var environment = await LibraryTestEnvironment.CreateAsync();
        var zipPath = Path.Combine(environment.SourcePath, "GO_2026S3_GT3_Race.zip");
        using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            var entry = archive.CreateEntry("Spa/Porsche/original-name.sto");
            await using var writer = new StreamWriter(entry.Open());
            await writer.WriteAsync("zip-setup");
        }

        var result = Assert.Single(await environment.Service.ImportAsync(
            zipPath,
            environment.ArchivePath,
            SetupSourceKind.DownloadsFolder,
            new SetupMetadata("GO Setups", "GT3", "Porsche 911 GT3 R", "Spa", null, "2026 S3", "Race")));

        Assert.Equal(SetupImportOutcome.Imported, result.Outcome);
        Assert.Equal("original-name.sto", Path.GetFileName(result.ArchivePath));
        Assert.True(File.Exists(zipPath));
    }

    [Fact]
    public async Task ZipExtractionWritesOnlySetupFiles()
    {
        await using var environment = await LibraryTestEnvironment.CreateAsync();
        var zipPath = Path.Combine(environment.SourcePath, "mixed.zip");
        using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            await using (var setup = new StreamWriter(archive.CreateEntry("setups/race.sto").Open()))
                await setup.WriteAsync("setup");
            await using (var ignored = new StreamWriter(archive.CreateEntry("tools/installer.exe").Open()))
                await ignored.WriteAsync("not-a-setup");
            await using (var notes = new StreamWriter(archive.CreateEntry("notes/readme.txt").Open()))
                await notes.WriteAsync("notes");
        }

        var extraction = Path.Combine(environment.RootPath, "Extracted");
        var files = await new SecureZipExtractor().ExtractAsync(zipPath, extraction);

        Assert.Single(files);
        Assert.EndsWith("race.sto", files[0], StringComparison.OrdinalIgnoreCase);
        Assert.Single(Directory.EnumerateFiles(extraction, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task ArchiveWithoutStoIsIgnoredBeforeExtractionLimitsAreEvaluated()
    {
        await using var environment = await LibraryTestEnvironment.CreateAsync();
        var zipPath = Path.Combine(environment.SourcePath, "software.zip");
        using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            var entry = archive.CreateEntry("installer.exe", CompressionLevel.SmallestSize);
            await using var stream = entry.Open();
            await stream.WriteAsync(new byte[1024 * 1024]);
        }

        var result = Assert.Single(await environment.Service.ImportAsync(
            zipPath, environment.ArchivePath, SetupSourceKind.DownloadsFolder));

        Assert.Equal(SetupImportOutcome.Unsupported, result.Outcome);
    }

    [Fact]
    public async Task DoesNotArchiveASetupRejectedBySynchronizationFilter()
    {
        await using var environment = await LibraryTestEnvironment.CreateAsync();
        var setupPath = Path.Combine(environment.SourcePath, "HYMO_26S3_ARX06_Fuji_R.sto");
        await File.WriteAllTextAsync(setupPath, "gtp-setup");

        var result = Assert.Single(await environment.Service.ImportAsync(
            setupPath,
            environment.ArchivePath,
            SetupSourceKind.DownloadsFolder,
            cancellationToken: default,
            metadataFilter: metadata => metadata.Category == "GT3"));

        Assert.Equal(SetupImportOutcome.Filtered, result.Outcome);
        Assert.Empty(Directory.EnumerateFiles(environment.ArchivePath, "*.sto", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task AppliesSynchronizationFilterToEverySetupInsideZip()
    {
        await using var environment = await LibraryTestEnvironment.CreateAsync();
        var zipPath = Path.Combine(environment.SourcePath, "setups.zip");
        using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            await using (var gt3 = new StreamWriter(archive.CreateEntry("VRS_M4GT3_R.sto").Open()))
            {
                await gt3.WriteAsync("gt3-setup");
            }
            await using (var gtp = new StreamWriter(archive.CreateEntry("HYMO_ARX06_R.sto").Open()))
            {
                await gtp.WriteAsync("gtp-setup");
            }
        }

        var results = await environment.Service.ImportAsync(
            zipPath,
            environment.ArchivePath,
            SetupSourceKind.DownloadsFolder,
            cancellationToken: default,
            metadataFilter: metadata => metadata.Category == "GT3");

        Assert.Contains(results, result => result.Outcome == SetupImportOutcome.Imported);
        Assert.Contains(results, result => result.Outcome == SetupImportOutcome.Filtered);
        Assert.Single(Directory.EnumerateFiles(environment.ArchivePath, "*.sto", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task RejectsZipWithConflictingDuplicateDestinationNamesBeforeWriting()
    {
        await using var environment = await LibraryTestEnvironment.CreateAsync();
        var zipPath = Path.Combine(environment.SourcePath, "duplicates.zip");
        using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            WriteZipEntry(archive, "same.sto", "setup 1");
            WriteZipEntry(archive, "same.sto", "setup 2");
        }
        await Assert.ThrowsAsync<InvalidDataException>(() => environment.Service.ImportAsync(zipPath, environment.ArchivePath, SetupSourceKind.DownloadsFolder));
        Assert.True(File.Exists(zipPath));
        Assert.Empty(Directory.EnumerateFiles(environment.ArchivePath, "*.sto", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task ImportsIdenticalEntriesOnceAndContinuesToTheNextZip()
    {
        await using var environment = await LibraryTestEnvironment.CreateAsync();
        var zipPath = Path.Combine(environment.SourcePath, "pack.zip");
        using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            using (var first = new ZipArchive(archive.CreateEntry("Porsche.zip").Open(), ZipArchiveMode.Create))
            {
                WriteZipEntry(first, "P1Doks_PorscheGTP_Monza_IMSA_E_26S4W12.sto", "identical setup");
                WriteZipEntry(first, "P1Doks_PorscheGTP_Monza_IMSA_E_26S4W12.sto", "identical setup");
            }
            using var second = new ZipArchive(archive.CreateEntry("BMW.zip").Open(), ZipArchiveMode.Create);
            WriteZipEntry(second, "VRS_M4GT3_R.sto", "another setup");
        }
        var results = await environment.Service.ImportAsync(zipPath, environment.ArchivePath, SetupSourceKind.DownloadsFolder);
        Assert.Equal(2, results.Count);
        Assert.All(results, result => Assert.Equal(SetupImportOutcome.Imported, result.Outcome));
        Assert.Equal(2, Directory.EnumerateFiles(environment.ArchivePath, "*.sto", SearchOption.AllDirectories).Count());
        Assert.True(File.Exists(zipPath));
    }

    [Fact]
    public async Task IdenticalEntriesStillCountTowardsTheZipEntryLimit()
    {
        await using var environment = await LibraryTestEnvironment.CreateAsync();
        var zipPath = Path.Combine(environment.SourcePath, "limit.zip");
        using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            WriteZipEntry(archive, "same.sto", "same setup");
            WriteZipEntry(archive, "same.sto", "same setup");
        }
        await Assert.ThrowsAsync<InvalidDataException>(() => new SecureZipExtractor(maximumEntries: 1)
            .ExtractAsync(zipPath, environment.ArchivePath));
        Assert.Empty(Directory.EnumerateFiles(environment.ArchivePath));
    }

    private static void WriteZipEntry(ZipArchive archive, string name, string content)
    {
        using var writer = new StreamWriter(archive.CreateEntry(name).Open());
        writer.Write(content);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ImportsZipSetupsOnlyThroughTheSecondArchiveLevel(bool includeSecondLevelSetup)
    {
        await using var environment = await LibraryTestEnvironment.CreateAsync();
        var outerPath = Path.Combine(environment.SourcePath, "outer.zip");
        using (var outer = ZipFile.Open(outerPath, ZipArchiveMode.Create))
        {
            foreach (var name in new[] { "._inner.zip", "__MACOSX/inner.rar", "__MACOSX/ghost.sto" })
            {
                using var metadata = new StreamWriter(outer.CreateEntry(name).Open());
                metadata.Write("Pas une archive ni un setup");
            }
            using var inner = new ZipArchive(outer.CreateEntry("inner.zip").Open(), ZipArchiveMode.Create);
            inner.CreateEntry("GT3/._VRS_M4GT3_R.sto");
            if (includeSecondLevelSetup)
            {
                using var setup = new StreamWriter(inner.CreateEntry("GT3/VRS_M4GT3_R.sto").Open());
                setup.Write("second level");
            }
            using var third = new ZipArchive(inner.CreateEntry("third.zip").Open(), ZipArchiveMode.Create);
            using var tooDeep = new StreamWriter(third.CreateEntry("VRS_M4GT3_Q.sto").Open());
            tooDeep.Write("third level");
        }

        var result = Assert.Single(await environment.Service.ImportAsync(
            outerPath, environment.ArchivePath, SetupSourceKind.DownloadsFolder));
        Assert.Equal(includeSecondLevelSetup ? SetupImportOutcome.Imported : SetupImportOutcome.Unsupported, result.Outcome);
        Assert.Equal(outerPath, result.SourcePath);
        Assert.Equal(includeSecondLevelSetup ? 1 : 0,
            Directory.EnumerateFiles(environment.ArchivePath, "*.sto", SearchOption.AllDirectories).Count());
        Assert.True(File.Exists(outerPath));
    }

    [Fact]
    public async Task NestedP1DoksPackCompletesMissingMetadataAndReportsMixedResults()
    {
        await using var environment = await LibraryTestEnvironment.CreateAsync();
        var path = Path.Combine(environment.SourcePath, "p1doks-26S4W12-IMSA-Monza.zip");
        const string innerName = "p1doks-IMSA-2026-Aston Martin GT3-Season_4-Week_11-Monza.zip";
        using (var outer = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            WriteZipEntry(outer, "P1Doks_M4GT3_R.sto", "outer setup");
            using var inner = new ZipArchive(outer.CreateEntry(innerName).Open(), ZipArchiveMode.Create);
            WriteZipEntry(inner, "P1Doks_Monza_R.sto", "aston without metadata");
            WriteZipEntry(inner, "P1Doks_M4GT3_Monza_Q_26S4W13.sto", "explicit bmw and week");
            WriteZipEntry(inner, "P1Doks_718GT4_Monza_R.sto", "filtered gt4");
        }

        var results = await environment.Service.ImportAsync(path, environment.ArchivePath,
            SetupSourceKind.DownloadsFolder, metadataFilter: metadata => metadata.Category == "GT3");
        var report = Assert.IsType<SynchronizationArchiveReport>(SynchronizationArchiveReport.From(results));
        Assert.Equal(SynchronizationFileState.ArchiveProcessed, report.State);
        Assert.Equal(3, report.Imported);
        Assert.Equal(0, report.Duplicates);
        Assert.Equal(1, report.Filtered);
        Assert.Equal(new[] { "Week 11", "Week 12", "Week 13" }, report.Weeks.Order());
        var filtered = Assert.Single(report.FilteredEntries);
        Assert.Contains(Path.Combine(innerName, "P1Doks_718GT4_Monza_R.sto"), filtered);
        Assert.Contains("catégorie : GT4", filtered);

        var setups = await new SetupQueryService(environment.Factory).GetAllAsync();
        Assert.Contains(setups, setup => setup.Car == "Aston Martin Vantage GT3 EVO" && setup.Week == 11);
        Assert.Contains(setups, setup => setup.Car == "BMW M4 GT3" && setup.Week == 13);
        Assert.Contains(setups, setup => setup.Car == "BMW M4 GT3" && setup.Week == 12);

        var reimport = await environment.Service.ImportAsync(path, environment.ArchivePath,
            SetupSourceKind.DownloadsFolder, metadataFilter: metadata => metadata.Category == "GT3");
        var secondReport = Assert.IsType<SynchronizationArchiveReport>(SynchronizationArchiveReport.From(reimport));
        Assert.Equal(SynchronizationFileState.ArchiveProcessed, secondReport.State);
        Assert.Equal(3, secondReport.Duplicates);
        Assert.Equal(1, secondReport.Filtered);
        Assert.Equal(SynchronizationFileState.Duplicate,
            SynchronizationArchiveReport.From(reimport.Where(item => item.Outcome == SetupImportOutcome.Duplicate).ToArray())?.State);
    }

    [Fact]
    public async Task ZipWithOnlyMacMetadataDoesNotContainSetups()
    {
        await using var environment = await LibraryTestEnvironment.CreateAsync();
        var path = Path.Combine(environment.SourcePath, "metadata.zip");
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            zip.CreateEntry("._setup.sto");
            zip.CreateEntry("__MACOSX/inner.zip");
        }
        Assert.False(new SecureZipExtractor().ContainsSetup(path, includeNestedArchives: true));
        var result = Assert.Single(await environment.Service.ImportAsync(
            path, environment.ArchivePath, SetupSourceKind.DownloadsFolder));
        Assert.Equal(SetupImportOutcome.Unsupported, result.Outcome);
    }

    [Fact]
    public async Task ExportsOneZipPerCarAndOnlyMarksIncludedSetups()
    {
        await using var environment = await LibraryTestEnvironment.CreateAsync();
        foreach (var name in new[] { "VRS_M4GT3_R", "VRS_M4GT3_Q", "HYMO_ARX06_R", "HYMO_ARX06_Q" })
        {
            var source = Path.Combine(environment.SourcePath, name + ".sto");
            await File.WriteAllTextAsync(source, name);
            await environment.Service.ImportAsync(source, environment.ArchivePath, SetupSourceKind.DownloadsFolder);
        }
        var query = new SetupQueryService(environment.Factory);
        var setups = await query.GetAllAsync();
        var omitted = setups.Single(setup => setup.OriginalFileName == "HYMO_ARX06_Q.sto");
        var selected = setups.Where(setup => setup.Id != omitted.Id).Select(setup => setup.Id).ToArray();
        var export = new SetupZipExportService(environment.Factory);
        var path = Path.Combine(environment.SourcePath, "pack.zip");

        Assert.True(await export.ExportAsync(selected, path));
        using (var pack = ZipFile.OpenRead(path))
        {
            Assert.Equal(2, pack.Entries.Count);
            var contents = new List<string>();
            foreach (var car in pack.Entries)
            {
                Assert.EndsWith(".zip", car.Name);
                using var inner = new ZipArchive(car.Open(), ZipArchiveMode.Read);
                foreach (var setup in inner.Entries)
                {
                    using var reader = new StreamReader(setup.Open());
                    contents.Add(await reader.ReadToEndAsync());
                }
            }
            Assert.Equal(new[] { "HYMO_ARX06_R", "VRS_M4GT3_Q", "VRS_M4GT3_R" }, contents.Order());
        }
        var reimport = await environment.Service.ImportAsync(path, environment.ArchivePath, SetupSourceKind.DownloadsFolder);
        Assert.Equal(3, reimport.Count);
        Assert.All(reimport, item => Assert.Equal(SetupImportOutcome.Duplicate, item.Outcome));
        Assert.All(setups, setup => Assert.True(File.Exists(setup.ArchivePath)));

        await Assert.ThrowsAsync<IOException>(() => export.ExportAsync([omitted.Id], path));
        var remaining = await query.GetPageAsync(new SetupPageRequest(0, 10, NeverExported: true,
            AddedFrom: omitted.DownloadedAtUtcSortKey, AddedBefore: omitted.DownloadedAtUtcSortKey + 1));
        Assert.Equal(omitted.Id, Assert.Single(remaining.Items).Id);
        Assert.Equal(0, (await query.GetPageAsync(new SetupPageRequest(0, 10, NeverExported: true,
            AddedBefore: omitted.DownloadedAtUtcSortKey))).TotalCount);
    }

    private sealed class LibraryTestEnvironment : IAsyncDisposable
    {
        private LibraryTestEnvironment(string rootPath, LocalSetupDbContextFactory factory, LibraryImportService service)
        {
            RootPath = rootPath;
            SourcePath = Directory.CreateDirectory(Path.Combine(rootPath, "Source")).FullName;
            ArchivePath = Directory.CreateDirectory(Path.Combine(rootPath, "Archive")).FullName;
            Factory = factory;
            Service = service;
        }

        public string RootPath { get; }
        public string SourcePath { get; }
        public string ArchivePath { get; }
        public LibraryImportService Service { get; }
        public LocalSetupDbContextFactory Factory { get; }

        public static async Task<LibraryTestEnvironment> CreateAsync()
        {
            var root = Path.Combine(Path.GetTempPath(), "IracingSetupManagerLibraryTests", Guid.NewGuid().ToString("N"));
            var factory = new LocalSetupDbContextFactory(Path.Combine(root, "setups.db"));
            await new SetupDatabase(factory).InitializeAsync();
            var sha = new Sha256Calculator();
            var service = new LibraryImportService(
                new SetupRepository(factory),
                sha,
                new ArchiveFileManager(sha),
                new SetupMetadataAnalyzer(),
                new ArchivePathBuilder(),
                new SecureZipExtractor(),
                new SecureRarExtractor());
            return new LibraryTestEnvironment(root, factory, service);
        }

        public ValueTask DisposeAsync()
        {
            if (Directory.Exists(RootPath))
            {
                Directory.Delete(RootPath, recursive: true);
            }

            return ValueTask.CompletedTask;
        }
    }
}
