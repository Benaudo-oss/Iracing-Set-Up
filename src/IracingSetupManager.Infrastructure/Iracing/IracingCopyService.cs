using IracingSetupManager.Core.Setups;
using IracingSetupManager.Infrastructure.Database;
using IracingSetupManager.Infrastructure.Database.Entities;
using Microsoft.EntityFrameworkCore;
using IracingSetupManager.Infrastructure.Files;
using IracingSetupManager.Infrastructure.Files.Import;
using System.Text.RegularExpressions;
using IracingSetupManager.Core.Catalog;
using System.Security.Cryptography;

namespace IracingSetupManager.Infrastructure.Iracing;

public enum IracingConflictChoice
{
    None,
    Skip,
    KeepBoth
}

public enum IracingConflictKind
{
    None,
    IdenticalContent,
    DifferentContent,
    DestinationUnreadable,
    SharedDestination
}

public enum IracingCopyTarget
{
    Personal,
    Team
}

public sealed record IracingCopyPlanItem(
    Guid SetupId,
    string OriginalFileName,
    string Car,
    string SourcePath,
    string DestinationPath,
    int? Week,
    SetupWeekKind WeekKind,
    bool HasConflict,
    IracingConflictChoice ConflictChoice = IracingConflictChoice.None,
    IracingConflictKind ConflictKind = IracingConflictKind.None);

public sealed record IracingCopyResult(int Copied, int Skipped, int AlreadyPresent = 0);
public sealed record SetupWeekChoice(int? Week, SetupWeekKind Kind)
{
    public static SetupWeekChoice Numeric(int week) => new(week, SetupWeekKind.Numeric);
    public static SetupWeekChoice Nec { get; } = new(null, SetupWeekKind.Nec);
    public static SetupWeekChoice NoWeek { get; } = new(null, SetupWeekKind.NoWeek);
}

public sealed class IracingCopyService(
    ISetupDbContextFactory contextFactory,
    IracingPathLayoutService? pathLayoutService = null,
    IAtomicFileOperations? atomicFileOperations = null)
{
    private readonly IracingPathLayoutService pathLayout = pathLayoutService ?? new IracingPathLayoutService(contextFactory);
    private readonly IAtomicFileOperations atomicFiles = atomicFileOperations ?? new AtomicFileOperations();
    private static readonly Regex WeekPattern = new(@"(?:^|[_\- ])W(?<week>0?[1-9]|1[0-3])(?:[_\- .]|$)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static string? DetectSetupsFolder()
    {
        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var detected = Path.Combine(documents, "iRacing", "setups");
        return Directory.Exists(detected) ? detected : null;
    }

    public async Task<IReadOnlyList<IracingCopyPlanItem>> CreatePlanAsync(
        IReadOnlyCollection<Guid> setupIds,
        string iracingSetupsFolder,
        IReadOnlyDictionary<Guid, int>? weekOverrides = null,
        string? teamName = null,
        IReadOnlyDictionary<Guid, SetupWeekChoice>? weekChoices = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(iracingSetupsFolder);
        var root = SecurePath.GetFullPath(iracingSetupsFolder);
        var availableCarFolders = Directory.Exists(root)
            ? Directory.EnumerateDirectories(root).Select(Path.GetFileName).Where(name => !string.IsNullOrWhiteSpace(name)).Cast<string>().ToList()
            : [];
        var ids = setupIds.Distinct().ToArray();
        var layout = await pathLayout.GetAsync(cancellationToken);

        await using var context = contextFactory.Create();
        var setups = (await context.Setups
            .Where(item => ids.Contains(item.Id) && item.Status == SetupStatus.Valide)
            .ToListAsync(cancellationToken))
            .Where(item => IsIdentifiedCar(item.Car))
            .OrderBy(item => item.Car)
            .ThenBy(item => item.OriginalFileName)
            .ToList();

        var weekMetadataChanged = false;
        foreach (var setup in setups)
        {
            var existingWeek = setup.Week ?? ReadWeek(setup.OriginalFileName);
            if (SetupWeekPresentation.EffectiveKind(existingWeek, setup.WeekKind) != SetupWeekKind.Unknown) continue;
            if (weekChoices?.TryGetValue(setup.Id, out var choice) != true || choice is null) continue;
            if (choice.Kind == SetupWeekKind.Numeric && choice.Week is not (>= 1 and <= 13))
                throw new ArgumentOutOfRangeException(nameof(weekChoices), "La Week numérique doit être comprise entre 1 et 13.");
            if (choice.Kind is SetupWeekKind.Unknown || choice.Kind == SetupWeekKind.Numeric && choice.Week is null)
                throw new ArgumentException("Le choix de Week est invalide.", nameof(weekChoices));
            setup.Week = choice.Kind == SetupWeekKind.Numeric ? choice.Week : null;
            setup.WeekKind = choice.Kind;
            weekMetadataChanged = true;
        }
        if (weekMetadataChanged) await context.SaveChangesAsync(cancellationToken);

        var plannedDestinations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return setups.SelectMany(setup =>
        {
            var isTeamCopy = !string.IsNullOrWhiteSpace(teamName);
            var week = setup.Week ?? ReadWeek(setup.OriginalFileName);
            var weekKind = SetupWeekPresentation.EffectiveKind(week, setup.WeekKind);
            if (weekKind == SetupWeekKind.Unknown && weekOverrides?.TryGetValue(setup.Id, out var overriddenWeek) == true)
            {
                if (overriddenWeek is < 1 or > 13) throw new ArgumentOutOfRangeException(nameof(weekOverrides), "La semaine doit être comprise entre 1 et 13.");
                week = overriddenWeek;
                weekKind = SetupWeekKind.Numeric;
            }

            var destinationCars = setup.Car.Equals(SetupCatalog.SharedSf23Name, StringComparison.OrdinalIgnoreCase)
                ? new[] { "Super Formula SF23 - Honda", "Super Formula SF23 - Toyota" }
                : new[] { setup.Car };
            var season = SanitizeSegment(setup.Season ?? "Saison inconnue").Replace(' ', '_');
            var weekFolder = weekKind switch
            {
                SetupWeekKind.Numeric when week is not null => isTeamCopy ? $"week_{week}" : $"Week {week:00}",
                SetupWeekKind.Nec => isTeamCopy ? "week_NEC" : "Week NEC",
                SetupWeekKind.NoWeek => isTeamCopy ? "sans_week" : "Sans Week",
                _ => isTeamCopy ? "week_inconnue" : "Week inconnue"
            };
            var dynamicSegments = layout.Select(element => element switch
            {
                "Season" => season,
                "Track" => GetTrackFolder(setup.Track, setup.TrackConfiguration),
                "Provider" => isTeamCopy
                    ? GetTeamProviderFolder(setup.Provider)
                    : SanitizeSegment(setup.Provider),
                "Week" => weekFolder,
                _ => throw new InvalidOperationException("L’arborescence de copie iRacing est invalide.")
            });
            return destinationCars.Select(car =>
            {
                var carFolder = SetupMetadataAnalyzer.ResolveIracingFolderName(car, availableCarFolders)
                    ?? SanitizeSegment(car);
                var g61Folder = isTeamCopy ? $"Garage 61 - {SanitizeSegment(teamName!)}" : "Garage 61";
                var destination = SecurePath.EnsureChildOf(
                    Path.Combine([root, carFolder, g61Folder, .. dynamicSegments, setup.OriginalFileName]),
                    root);
                var conflictKind = GetConflictKind(setup.ArchivePath, destination);
                if (!plannedDestinations.Add(destination) && conflictKind == IracingConflictKind.None)
                    conflictKind = IracingConflictKind.SharedDestination;
                return new IracingCopyPlanItem(setup.Id, setup.OriginalFileName, car, setup.ArchivePath,
                    destination, week, weekKind,
                    conflictKind is not (IracingConflictKind.None or IracingConflictKind.IdenticalContent),
                    ConflictKind: conflictKind);
            });
        }).ToList();
    }

    public async Task<IracingCopyResult> ExecuteAsync(
        IReadOnlyCollection<IracingCopyPlanItem> plan,
        bool confirmed,
        IracingCopyTarget target = IracingCopyTarget.Personal,
        CancellationToken cancellationToken = default)
    {
        if (!confirmed)
        {
            throw new InvalidOperationException("La copie doit être confirmée après affichage de l’aperçu.");
        }

        if (plan.Any(item => item.HasConflict && item.ConflictChoice == IracingConflictChoice.None))
        {
            throw new InvalidOperationException("Chaque conflit doit être résolu avant la copie.");
        }

        if (plan.Any(item => item.WeekKind == SetupWeekKind.Unknown))
        {
            throw new InvalidOperationException("Indiquez une semaine comprise entre 1 et 13 pour chaque setup avant la copie.");
        }

        var planIds = plan.Select(item => item.SetupId).Distinct().ToArray();
        HashSet<Guid> sharedSf23;
        await using (var context = contextFactory.Create())
        {
            var validatedSetups = await context.Setups.AsNoTracking()
                .Where(item => planIds.Contains(item.Id) && item.Status == SetupStatus.Valide)
                .Select(item => new { item.Id, item.Car })
                .ToListAsync(cancellationToken);
            if (validatedSetups.Count != planIds.Length)
            {
                throw new InvalidOperationException("La copie contient un setup qui n’est plus validé.");
            }
            if (validatedSetups.Any(item => !IsIdentifiedCar(item.Car)))
            {
                throw new InvalidOperationException("La voiture doit être identifiée avant la copie vers iRacing.");
            }
            sharedSf23 = validatedSetups.Where(item => item.Car == SetupCatalog.SharedSf23Name)
                .Select(item => item.Id).ToHashSet();
        }

        var copied = 0;
        var skipped = 0;
        var alreadyPresent = 0;
        var completedSf23 = new Dictionary<Guid, HashSet<string>>();
        bool IsSetupComplete(IracingCopyPlanItem item)
        {
            if (!sharedSf23.Contains(item.SetupId)) return true;
            if (!completedSf23.TryGetValue(item.SetupId, out var destinations))
                completedSf23[item.SetupId] = destinations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            return destinations.Add(item.DestinationPath) && destinations.Count == 2;
        }

        foreach (var item in plan)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var actualConflict = GetConflictKind(item.SourcePath, item.DestinationPath);
            if (actualConflict == IracingConflictKind.IdenticalContent)
            {
                if (IsSetupComplete(item))
                    await RecordCopySuccessAsync(item.SetupId, target, CancellationToken.None, alreadyPresent: true);
                alreadyPresent++;
                continue;
            }

            if (item.ConflictChoice == IracingConflictChoice.Skip)
            {
                skipped++;
                continue;
            }

            if (!File.Exists(item.SourcePath))
            {
                throw new FileNotFoundException("Le fichier original est absent de l’archive.", item.SourcePath);
            }

            if (actualConflict != IracingConflictKind.None && item.ConflictChoice != IracingConflictChoice.KeepBoth)
                throw new IOException("Un fichier différent existe à la destination. Actualisez l’aperçu pour choisir comment le traiter.");

            var destination = actualConflict == IracingConflictKind.None
                ? item.DestinationPath
                : FindAvailablePath(item.DestinationPath);
            await atomicFiles.CopyAsync(item.SourcePath, destination, cancellationToken);
            try
            {
                // Once the destination has been published atomically, its success must be
                // persisted even if the user requests cancellation before the next file.
                if (IsSetupComplete(item))
                    await RecordCopySuccessAsync(item.SetupId, target, CancellationToken.None);
            }
            catch
            {
                AtomicFileOperations.TryDelete(destination);
                throw;
            }
            copied++;
        }

        return new IracingCopyResult(copied, skipped, alreadyPresent);
    }

    private async Task RecordCopySuccessAsync(
        Guid setupId,
        IracingCopyTarget target,
        CancellationToken cancellationToken,
        bool alreadyPresent = false)
    {
        await using var context = contextFactory.Create();
        var setup = await context.Setups.SingleOrDefaultAsync(
            item => item.Id == setupId && item.Status == SetupStatus.Valide,
            cancellationToken)
            ?? throw new InvalidOperationException("Le setup n’est plus validé.");
        var copiedAt = DateTimeOffset.UtcNow;
        if (target == IracingCopyTarget.Team)
        {
            setup.LastCopiedToIracingTeamAtUtc = copiedAt;
            setup.IracingTeamCopyCount++;
        }
        else
        {
            setup.LastCopiedToIracingAtUtc = copiedAt;
            setup.IracingCopyCount++;
        }

        context.SetupChangeHistory.Add(new SetupChangeHistoryEntity
        {
            SetupId = setup.Id,
            OriginalFileName = setup.OriginalFileName,
            ChangeType = alreadyPresent
                ? target == IracingCopyTarget.Team ? "Déjà présent dans G61 Team" : "Déjà présent dans G61 Perso"
                : target == IracingCopyTarget.Team ? "Copie vers iRacing Team" : "Copie vers iRacing",
            ChangedAtUtc = copiedAt
        });
        await context.SaveChangesAsync(cancellationToken);
    }

    private static string FindAvailablePath(string path)
    {
        var directory = Path.GetDirectoryName(path)!;
        var name = Path.GetFileNameWithoutExtension(path);
        var extension = Path.GetExtension(path);
        for (var index = 2; ; index++)
        {
            var candidate = Path.Combine(directory, $"{name} ({index}){extension}");
            if (!File.Exists(candidate))
            {
                return candidate;
            }
        }
    }

    private static IracingConflictKind GetConflictKind(string sourcePath, string destinationPath)
    {
        if (!File.Exists(destinationPath)) return IracingConflictKind.None;
        try
        {
            var source = new FileInfo(sourcePath);
            var destination = new FileInfo(destinationPath);
            if (!source.Exists || source.Length != destination.Length) return IracingConflictKind.DifferentContent;

            using var sourceStream = File.OpenRead(sourcePath);
            using var destinationStream = File.OpenRead(destinationPath);
            var sourceHash = SHA256.HashData(sourceStream);
            var destinationHash = SHA256.HashData(destinationStream);
            return sourceHash.AsSpan().SequenceEqual(destinationHash)
                ? IracingConflictKind.IdenticalContent
                : IracingConflictKind.DifferentContent;
        }
        catch (IOException)
        {
            return IracingConflictKind.DestinationUnreadable;
        }
        catch (UnauthorizedAccessException)
        {
            return IracingConflictKind.DestinationUnreadable;
        }
    }

    private static string GetTrackFolder(string track, string? configuration)
    {
        var canonical = SetupCatalog.CanonicalizeTrack(track);
        if (canonical.Equals("Circuit Paul Ricard", StringComparison.OrdinalIgnoreCase)) return "Paul-Pastis";
        if (canonical.Equals("Circuit des 24 Heures du Mans", StringComparison.OrdinalIgnoreCase) &&
            (string.Equals(configuration, "Bugatti Circuit", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(configuration, "Circuit Bugatti", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(configuration, "Bugatti", StringComparison.OrdinalIgnoreCase)))
            return "Bugatti Circuit";

        return SanitizeSegment(track);
    }

    private static string GetTeamProviderFolder(string provider) =>
        SanitizeSegment(SetupCatalog.GetTeamFolderCode(provider));

    private static string SanitizeSegment(string value)
    {
        var result = value.Trim();
        foreach (var invalid in Path.GetInvalidFileNameChars())
        {
            result = result.Replace(invalid, '_');
        }

        return string.IsNullOrWhiteSpace(result) ? "Voiture à identifier" : result;
    }


    private static bool IsIdentifiedCar(string? car) =>
        !string.IsNullOrWhiteSpace(car) &&
        !car.Equals("À identifier", StringComparison.OrdinalIgnoreCase) &&
        !car.Equals("Voiture à identifier", StringComparison.OrdinalIgnoreCase);

    private static int? ReadWeek(string fileName)
    {
        var match = WeekPattern.Match(fileName);
        return match.Success && int.TryParse(match.Groups["week"].Value, out var week) ? week : null;
    }
}
