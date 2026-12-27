using IracingSetupManager.Infrastructure.Database;
using IracingSetupManager.Infrastructure.Files;

namespace IracingSetupManager.Infrastructure.Settings;

public sealed class ArchivePathService(
    ISetupDbContextFactory contextFactory,
    IArchiveFolderPicker folderPicker)
{
    private const string ArchivePathKey = "ArchivePath";

    public Task<string?> GetAsync(CancellationToken cancellationToken = default) =>
        GetSavedPathAsync(cancellationToken);

    public async Task<string?> GetOrChooseAsync(CancellationToken cancellationToken = default)
    {
        var savedPath = await GetSavedPathAsync(cancellationToken);
        if (!string.IsNullOrWhiteSpace(savedPath))
        {
            return savedPath;
        }

        var selectedPath = await folderPicker.PickArchiveFolderAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(selectedPath))
        {
            return null;
        }

        return await SaveAsync(selectedPath, cancellationToken);
    }

    public async Task<string> ChangeAsync(string path, CancellationToken cancellationToken = default) =>
        await SaveAsync(path, cancellationToken);

    private Task<string?> GetSavedPathAsync(CancellationToken cancellationToken) =>
        ApplicationSettingStore.ReadAsync(contextFactory, ArchivePathKey, cancellationToken);

    private async Task<string> SaveAsync(string path, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var normalizedPath = SecurePath.GetFullPath(path);
        Directory.CreateDirectory(normalizedPath);

        await ApplicationSettingStore.SaveAsync(contextFactory, ArchivePathKey, normalizedPath, cancellationToken);
        return normalizedPath;
    }
}
