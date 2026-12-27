namespace IracingSetupManager.Infrastructure.Database;

using Microsoft.EntityFrameworkCore;
using IracingSetupManager.Core.Catalog;

public sealed class SetupDatabase(ISetupDbContextFactory contextFactory)
{
    public const int CurrentSchemaVersion = 12;
    private const string MonitoredFileStateSchema =
        """
        CREATE TABLE IF NOT EXISTS "MonitoredFileStates" (
            "PathKey" TEXT NOT NULL CONSTRAINT "PK_MonitoredFileStates" PRIMARY KEY,
            "Length" INTEGER NOT NULL,
            "LastWriteTimeUtcTicks" INTEGER NOT NULL,
            "LastExaminedAtUtc" TEXT NOT NULL
        );
        CREATE INDEX IF NOT EXISTS "IX_MonitoredFileStates_LastExaminedAtUtc"
            ON "MonitoredFileStates" ("LastExaminedAtUtc");
        """;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using var context = contextFactory.Create();
        await context.Database.EnsureCreatedAsync(cancellationToken);
        await ConfigureConnectionAsync(context, cancellationToken);
        const string initialSchema = $"""
            CREATE TABLE IF NOT EXISTS "SetupChangeHistory" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_SetupChangeHistory" PRIMARY KEY AUTOINCREMENT,
                "SetupId" TEXT NOT NULL,
                "OriginalFileName" TEXT NOT NULL,
                "ChangeType" TEXT NOT NULL,
                "PreviousStatus" TEXT NULL,
                "NewStatus" TEXT NULL,
                "PreviousRating" INTEGER NULL,
                "NewRating" INTEGER NULL,
                "PreviousComment" TEXT NULL,
                "NewComment" TEXT NULL,
                "ChangedAtUtc" TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_SetupChangeHistory_SetupId_ChangedAtUtc"
                ON "SetupChangeHistory" ("SetupId", "ChangedAtUtc");
            CREATE INDEX IF NOT EXISTS "IX_SetupChangeHistory_ChangedAtUtc"
                ON "SetupChangeHistory" ("ChangedAtUtc");
            CREATE TABLE IF NOT EXISTS "TrackCatalog" (
                "IracingFolderName" TEXT NOT NULL CONSTRAINT "PK_TrackCatalog" PRIMARY KEY,
                "TrackName" TEXT NOT NULL,
                "Configuration" TEXT NULL,
                "NormalizedAlias" TEXT NOT NULL,
                "LastSeenAtUtc" TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_TrackCatalog_NormalizedAlias"
                ON "TrackCatalog" ("NormalizedAlias");
            CREATE TABLE IF NOT EXISTS "RecognitionAliases" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_RecognitionAliases" PRIMARY KEY AUTOINCREMENT,
                "Kind" TEXT NOT NULL,
                "Alias" TEXT NOT NULL,
                "NormalizedAlias" TEXT NOT NULL,
                "CanonicalValue" TEXT NOT NULL,
                "CreatedAtUtc" TEXT NOT NULL,
                "UpdatedAtUtc" TEXT NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_RecognitionAliases_Kind_NormalizedAlias"
                ON "RecognitionAliases" ("Kind", "NormalizedAlias");
            {MonitoredFileStateSchema}
            CREATE TABLE IF NOT EXISTS "SchemaMigrations" (
                "Version" INTEGER NOT NULL CONSTRAINT "PK_SchemaMigrations" PRIMARY KEY,
                "AppliedAtUtc" TEXT NOT NULL
            );
            """;
        await context.Database.ExecuteSqlRawAsync(initialSchema, cancellationToken);
        // Repair required columns from their physical schema instead of trusting only
        // the migration ledger. This also heals databases created by an interrupted update.
        await RepairRequiredSchemaAsync(context, cancellationToken);
        await ApplyPendingMigrationsAsync(context, cancellationToken);
    }

    private static Task ConfigureConnectionAsync(
        SetupDbContext context,
        CancellationToken cancellationToken) =>
        ExecuteSetupSchemaCommandAsync(
            context,
            "PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL; PRAGMA busy_timeout=15000; PRAGMA wal_autocheckpoint=1000;",
            cancellationToken);

    public async Task<int> GetSchemaVersionAsync(CancellationToken cancellationToken = default)
    {
        await using var context = contextFactory.Create();
        return await ReadSchemaVersionAsync(context, cancellationToken);
    }

    private static async Task ApplyPendingMigrationsAsync(
        SetupDbContext context,
        CancellationToken cancellationToken)
    {
        var version = await ReadSchemaVersionAsync(context, cancellationToken);
        if (version >= CurrentSchemaVersion) return;
        (int Version, Func<Task> Apply)[] migrations =
        [
            (1, async () =>
            {
                await EnsureSetupColumnAsync(context, "LastCopiedToIracingAtUtc", "TEXT NULL", cancellationToken);
                await EnsureSetupColumnAsync(context, "IracingCopyCount", "INTEGER NOT NULL DEFAULT 0", cancellationToken);
                await EnsureSetupColumnAsync(context, "LastCopiedToIracingTeamAtUtc", "TEXT NULL", cancellationToken);
                await EnsureSetupColumnAsync(context, "IracingTeamCopyCount", "INTEGER NOT NULL DEFAULT 0", cancellationToken);
            }),
            (2, () => RemoveLegacyGarage61UploadSchemaAsync(context, cancellationToken)),
            (3, () => context.Database.ExecuteSqlRawAsync(
                """
                UPDATE "Setups" SET "Status" = 'AVerifier' WHERE "Status" IN ('Nouveau', 'ACorriger');
                UPDATE "SetupChangeHistory" SET "PreviousStatus" = 'AVerifier' WHERE "PreviousStatus" IN ('Nouveau', 'ACorriger');
                UPDATE "SetupChangeHistory" SET "NewStatus" = 'AVerifier' WHERE "NewStatus" IN ('Nouveau', 'ACorriger');
                """,
                cancellationToken)),
            (4, () => Task.CompletedTask),
            (5, async () =>
            {
                await EnsureSetupColumnAsync(context, "Week", "INTEGER NULL", cancellationToken);
                await context.Database.ExecuteSqlRawAsync(
                    "CREATE INDEX IF NOT EXISTS \"IX_Setups_Season_Week\" ON \"Setups\" (\"Season\", \"Week\");",
                    cancellationToken);
            }),
            (6, () => RepairRequiredSchemaAsync(context, cancellationToken)),
            (7, async () =>
            {
                await EnsureSetupColumnAsync(context, "WeekKind", "TEXT NOT NULL DEFAULT 'Unknown'", cancellationToken);
                await context.Database.ExecuteSqlRawAsync(
                    """
                    UPDATE "Setups" SET "WeekKind" = 'Numeric' WHERE "Week" BETWEEN 1 AND 13;
                    CREATE INDEX IF NOT EXISTS "IX_Setups_WeekKind_Week" ON "Setups" ("WeekKind", "Week");
                    """,
                cancellationToken);
            }),
            (8, () => EnsureMonitoredFileStateSchemaAsync(context, cancellationToken)),
            (9, () => EnsureSetupSortKeySchemaAsync(context, cancellationToken)),
            (10, () => EnsureSetupColumnAsync(context, "LastExportedAtUtc", "TEXT NULL", cancellationToken)),
            (11, () => EnsureProviderDirectorySchemaAsync(context, cancellationToken)),
            (12, () => context.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE \"Setups\" SET \"Provider\" = {SetupCatalog.PdsProviderName} WHERE \"Provider\" = 'PDS' COLLATE NOCASE;",
                cancellationToken))
        ];
        foreach (var migration in migrations)
        {
            if (migration.Version > version)
                await RunMigrationAsync(context, migration.Version, migration.Apply, cancellationToken);
        }
    }

    private static async Task RepairRequiredSchemaAsync(
        SetupDbContext context,
        CancellationToken cancellationToken)
    {
        await EnsureSetupColumnAsync(context, "LastExportedAtUtc", "TEXT NULL", cancellationToken);
        await EnsureProviderDirectorySchemaAsync(context, cancellationToken);
        await EnsureSetupColumnAsync(context, "Week", "INTEGER NULL", cancellationToken);
        await EnsureSetupColumnAsync(context, "WeekKind", "TEXT NOT NULL DEFAULT 'Unknown'", cancellationToken);
        await context.Database.ExecuteSqlRawAsync(
            """
            UPDATE "Setups" SET "WeekKind" = 'Numeric' WHERE "Week" BETWEEN 1 AND 13 AND "WeekKind" = 'Unknown';
            CREATE INDEX IF NOT EXISTS "IX_Setups_Season_Week" ON "Setups" ("Season", "Week");
            CREATE INDEX IF NOT EXISTS "IX_Setups_WeekKind_Week" ON "Setups" ("WeekKind", "Week");
            """,
            cancellationToken);
        await EnsureMonitoredFileStateSchemaAsync(context, cancellationToken);
        await EnsureSetupSortKeySchemaAsync(context, cancellationToken);
    }

    private static async Task EnsureProviderDirectorySchemaAsync(SetupDbContext context, CancellationToken cancellationToken)
    {
        await EnsureSetupColumnAsync(context, "ProviderDirectoryFields", "INTEGER NOT NULL DEFAULT 0", cancellationToken);
        await EnsureSetupColumnAsync(context, "CarRecognitionConflict", "TEXT NULL", cancellationToken);
    }

    private static async Task EnsureSetupSortKeySchemaAsync(
        SetupDbContext context,
        CancellationToken cancellationToken)
    {
        await EnsureSetupColumnAsync(context, "DownloadedAtUtcSortKey", "INTEGER NOT NULL DEFAULT 0", cancellationToken);
        await context.Database.ExecuteSqlRawAsync(
            """
            UPDATE "Setups"
            SET "DownloadedAtUtcSortKey" = CAST(strftime('%s', "DownloadedAtUtc") AS INTEGER) * 1000
            WHERE "DownloadedAtUtcSortKey" = 0;
            CREATE INDEX IF NOT EXISTS "IX_Setups_DownloadedAtUtcSortKey"
                ON "Setups" ("DownloadedAtUtcSortKey");
            """,
            cancellationToken);
    }

    private static Task EnsureMonitoredFileStateSchemaAsync(
        SetupDbContext context,
        CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlRawAsync(MonitoredFileStateSchema, cancellationToken);

    private static async Task RunMigrationAsync(
        SetupDbContext context,
        int version,
        Func<Task> migration,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await migration();
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO \"SchemaMigrations\" (\"Version\", \"AppliedAtUtc\") VALUES ({version}, {DateTimeOffset.UtcNow});",
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static Task<int> ReadSchemaVersionAsync(
        SetupDbContext context,
        CancellationToken cancellationToken) =>
        context.WithCommandAsync(
            "SELECT COALESCE(MAX(\"Version\"), 0) FROM \"SchemaMigrations\";",
            async command => Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken), System.Globalization.CultureInfo.InvariantCulture),
            cancellationToken);

    private static async Task RemoveLegacyGarage61UploadSchemaAsync(
        SetupDbContext context,
        CancellationToken cancellationToken)
    {
        await context.Database.ExecuteSqlRawAsync(
            """
            UPDATE "Setups" SET "Status" = 'Valide' WHERE "Status" IN ('EnvoyeVersGarage61', 'ErreurEnvoi');
            UPDATE "SetupChangeHistory" SET "PreviousStatus" = 'Valide' WHERE "PreviousStatus" IN ('EnvoyeVersGarage61', 'ErreurEnvoi');
            UPDATE "SetupChangeHistory" SET "NewStatus" = 'Valide' WHERE "NewStatus" IN ('EnvoyeVersGarage61', 'ErreurEnvoi');
            DROP INDEX IF EXISTS "IX_Setups_IsPrivate_Garage61ExportApproved_Status";
            """,
            cancellationToken);

        string[] legacyColumns =
        [
            "IsPrivate",
            "Garage61ExportApproved",
            "SentToGarage61AtUtc",
            "Garage61Succeeded",
            "Garage61Result",
            "Garage61SetupId",
            "Garage61SetupUrl"
        ];
        foreach (var column in legacyColumns)
        {
            await DropSetupColumnIfExistsAsync(context, column, cancellationToken);
        }
    }

    private static async Task EnsureSetupColumnAsync(
        SetupDbContext context,
        string columnName,
        string definition,
        CancellationToken cancellationToken)
    {
        if (await SetupColumnExistsAsync(context, columnName, cancellationToken)) return;
        await ExecuteSetupSchemaCommandAsync(
            context,
            $"ALTER TABLE \"Setups\" ADD COLUMN \"{columnName}\" {definition};",
            cancellationToken);
    }

    private static async Task DropSetupColumnIfExistsAsync(
        SetupDbContext context,
        string columnName,
        CancellationToken cancellationToken)
    {
        if (!await SetupColumnExistsAsync(context, columnName, cancellationToken)) return;
        await ExecuteSetupSchemaCommandAsync(
            context,
            $"ALTER TABLE \"Setups\" DROP COLUMN \"{columnName}\";",
            cancellationToken);
    }

    private static Task ExecuteSetupSchemaCommandAsync(
        SetupDbContext context,
        string sql,
        CancellationToken cancellationToken) =>
        context.WithCommandAsync(sql, command => command.ExecuteNonQueryAsync(cancellationToken), cancellationToken);

    private static Task<bool> SetupColumnExistsAsync(
        SetupDbContext context,
        string columnName,
        CancellationToken cancellationToken) =>
        context.WithCommandAsync(
            "PRAGMA table_info(\"Setups\");",
            async command =>
            {
                await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                    if (reader.GetString(1).Equals(columnName, StringComparison.OrdinalIgnoreCase)) return true;
                return false;
            },
            cancellationToken);
}
