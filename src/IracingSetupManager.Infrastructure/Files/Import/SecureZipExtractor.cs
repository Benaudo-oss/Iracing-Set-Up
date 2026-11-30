using System.Buffers;
using System.IO.Compression;

namespace IracingSetupManager.Infrastructure.Files.Import;

public sealed class SecureZipExtractor(
    int maximumEntries = 10_000,
    long maximumUncompressedBytes = 2L * 1024 * 1024 * 1024,
    long maximumEntryBytes = 256L * 1024 * 1024,
    int maximumCompressionRatio = 200,
    IAtomicFileOperations? atomicFileOperations = null)
{
    private readonly IAtomicFileOperations atomicFiles = atomicFileOperations ?? new AtomicFileOperations();

    public bool ContainsSetup(string zipPath, CancellationToken cancellationToken = default, bool includeNestedArchives = false, bool nestedOnly = false)
    {
        using var archive = ZipFile.OpenRead(SecurePath.GetFullPath(zipPath));
        foreach (var entry in archive.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!string.IsNullOrEmpty(entry.Name) &&
                !ArchiveImportEntry.IsMacMetadata(entry.FullName) &&
                (nestedOnly ? ArchiveImportEntry.IsArchive(entry.Name) : ArchiveImportEntry.IsSupported(entry.Name, includeNestedArchives))) return true;
        }
        return false;
    }

    public async Task<IReadOnlyList<string>> ExtractAsync(string zipPath, string destinationDirectory, CancellationToken cancellationToken = default, bool includeNestedArchives = false)
    {
        var source = SecurePath.GetFullPath(zipPath);
        var destinationRoot = SecurePath.GetFullPath(destinationDirectory);
        Directory.CreateDirectory(destinationRoot);

        using var archive = ZipFile.OpenRead(source);
        long totalSize = 0;
        var entryCount = 0;
        var entries = new List<(ZipArchiveEntry Entry, string Destination)>();
        var destinations = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in archive.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrEmpty(entry.Name) ||
                ArchiveImportEntry.IsMacMetadata(entry.FullName) ||
                !ArchiveImportEntry.IsSupported(entry.Name, includeNestedArchives)) continue;
            if (++entryCount > maximumEntries) throw new InvalidDataException("L'archive contient trop de setups.");
            totalSize = checked(totalSize + entry.Length);
            if (totalSize > maximumUncompressedBytes) throw new InvalidDataException("L'archive dépasse la taille maximale autorisée.");
            if (entry.Length > maximumEntryBytes) throw new InvalidDataException("Un fichier de l'archive dépasse la taille maximale autorisée.");
            if (entry.Length > 0 && (entry.CompressedLength == 0 || entry.Length / Math.Max(1, entry.CompressedLength) > maximumCompressionRatio))
                throw new InvalidDataException("Le taux de compression de l'archive est anormalement élevé.");
            if (IsSymbolicLink(entry)) throw new InvalidDataException("Les liens symboliques ne sont pas autorisés dans une archive.");

            SecurePath.ValidateArchiveEntry(entry.FullName);
            var destination = SecurePath.EnsureChildOf(Path.Combine(destinationRoot, entry.FullName), destinationRoot);
            if (destinations.TryGetValue(destination, out var first))
            {
                if (!await HaveIdenticalContentAsync(first, entry, cancellationToken))
                    throw new InvalidDataException($"L'archive contient des contenus différents pour le même fichier : {entry.Name}.");
                continue;
            }
            destinations.Add(destination, entry);
            entries.Add((entry, destination));
        }

        var extracted = new List<string>();
        foreach (var (entry, destination) in entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await atomicFiles.WriteAsync(destination, async (output, token) =>
            {
                await using var input = entry.Open();
                await input.CopyToAsync(output, token);
            }, cancellationToken);
            extracted.Add(destination);
        }
        return extracted;
    }

    private static async Task<bool> HaveIdenticalContentAsync(
        ZipArchiveEntry first, ZipArchiveEntry second, CancellationToken cancellationToken)
    {
        if (first.Length != second.Length) return false;
        const int blockSize = 32 * 1024;
        var left = ArrayPool<byte>.Shared.Rent(blockSize);
        var right = ArrayPool<byte>.Shared.Rent(blockSize);
        try
        {
            await using var firstStream = first.Open();
            await using var secondStream = second.Open();
            // Compare only the size already checked against the archive limits.
            var remaining = first.Length;
            while (remaining > 0)
            {
                var size = (int)Math.Min(remaining, blockSize);
                await firstStream.ReadExactlyAsync(left.AsMemory(0, size), cancellationToken);
                await secondStream.ReadExactlyAsync(right.AsMemory(0, size), cancellationToken);
                if (!left.AsSpan(0, size).SequenceEqual(right.AsSpan(0, size))) return false;
                remaining -= size;
            }
            if (await firstStream.ReadAsync(left.AsMemory(0, 1), cancellationToken) != 0 ||
                await secondStream.ReadAsync(right.AsMemory(0, 1), cancellationToken) != 0)
                throw new InvalidDataException("La taille réelle d'une entrée ZIP diffère de la taille annoncée.");
            return true;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(left);
            ArrayPool<byte>.Shared.Return(right);
        }
    }

    private static bool IsSymbolicLink(ZipArchiveEntry entry) => ((entry.ExternalAttributes >> 16) & 0xF000) == 0xA000;
}
