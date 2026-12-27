using IracingSetupManager.Infrastructure.Database;
using IracingSetupManager.Infrastructure.Database.Entities;
using Microsoft.EntityFrameworkCore;

namespace IracingSetupManager.Infrastructure.Settings;

internal static class ApplicationSettingStore
{
    public static async Task<string?> ReadAsync(ISetupDbContextFactory factory, string key, CancellationToken token)
    {
        await using var context = factory.Create();
        return await context.ApplicationSettings
            .Where(item => item.Key == key)
            .Select(item => item.Value)
            .SingleOrDefaultAsync(token);
    }

    public static async Task<bool> ReadBooleanAsync(
        ISetupDbContextFactory factory, string key, bool defaultValue, CancellationToken token) =>
        bool.TryParse(await ReadAsync(factory, key, token), out var value) ? value : defaultValue;

    public static async Task SaveAsync(ISetupDbContextFactory factory, string key, string value, CancellationToken token)
    {
        await using var context = factory.Create();
        var setting = await context.ApplicationSettings.FindAsync([key], token);
        var now = DateTimeOffset.UtcNow;
        if (setting is null)
            context.ApplicationSettings.Add(new ApplicationSettingEntity { Key = key, Value = value, UpdatedAtUtc = now });
        else
        {
            setting.Value = value;
            setting.UpdatedAtUtc = now;
        }
        await context.SaveChangesAsync(token);
    }
}
