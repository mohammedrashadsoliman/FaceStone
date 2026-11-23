using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using FaceStone.Web.Data;

namespace FaceStone.Web.Services;

/// <summary>
/// Service responsible for performing a controlled, one-time complete data purge on the production database upon deployment.
/// Strictly guarded by multiple safety checks:
/// 1. Machine / Development environment check (NEVER runs locally on developer workstation).
/// 2. Explicit configuration flag ('DatabaseReset:Enabled = true').
/// 3. Explicit authorization key ('DatabaseReset:AuthorizationKey = CONFIRM_PRODUCTION_DATABASE_RESET_2026').
/// 4. One-time database journal table ('__DatabaseResetLog') ensuring it cannot execute more than once.
/// 5. SQL Server distributed application lock ensuring concurrency safety.
/// Preserves database structure, tables, columns, indexes, foreign keys, constraints, and __EFMigrationsHistory.
/// </summary>
public static class ProductionDatabaseResetService
{
    public const string ExpectedAuthorizationKey = "CONFIRM_PRODUCTION_DATABASE_RESET_2026";
    public const string ExecutionJournalTable = "__DatabaseResetLog";
    public const string ExecutionToken = "PROD_RESET_2026_INITIAL_CLEANUP";

    public static async Task ExecuteResetIfAuthorizedAsync(
        FaceStoneDbContext db,
        IConfiguration configuration,
        IWebHostEnvironment environment,
        ILogger logger)
    {
        // SAFETY GATE 1: Strictly bypass on local developer workstation or Development environment
        if (environment.IsDevelopment() ||
            string.Equals(Environment.MachineName, "DESKTOP-OVKNQTJ", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogInformation("[DB RESET SAFETY] Local development environment detected ({Machine}, {Env}). Database reset is strictly disabled locally.",
                Environment.MachineName, environment.EnvironmentName);
            return;
        }

        var connectionString = db.Database.GetConnectionString() ?? string.Empty;
        if (connectionString.Contains("DESKTOP-OVKNQTJ", StringComparison.OrdinalIgnoreCase) ||
            connectionString.Contains("localhost", StringComparison.OrdinalIgnoreCase) ||
            connectionString.Contains("127.0.0.1", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogInformation("[DB RESET SAFETY] Connection string targets local database. Database reset bypassed.");
            return;
        }

        // SAFETY GATE 2: Configuration Enabled Flag
        var isEnabled = configuration.GetValue<bool>("DatabaseReset:Enabled");
        if (!isEnabled)
        {
            logger.LogInformation("[DB RESET] DatabaseReset:Enabled is false. Skipping production reset.");
            return;
        }

        // SAFETY GATE 3: Authorization Key Validation
        var authKey = configuration.GetValue<string>("DatabaseReset:AuthorizationKey");
        if (string.IsNullOrWhiteSpace(authKey) || authKey != ExpectedAuthorizationKey)
        {
            logger.LogWarning("[DB RESET SAFETY] DatabaseReset:Enabled is true, but AuthorizationKey is missing or invalid. Execution rejected.");
            return;
        }

        logger.LogWarning("[DB RESET INITIATED] Authorized production database reset requested for database: {DbName} on host: {Host}",
            db.Database.GetDbConnection().Database,
            new SqlConnectionStringBuilder(connectionString).DataSource);

        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        var rawConnection = db.Database.GetDbConnection();
        if (rawConnection.State != ConnectionState.Open)
        {
            await rawConnection.OpenAsync(cts.Token);
        }

        using var sqlConn = new SqlConnection(connectionString);
        await sqlConn.OpenAsync(cts.Token);

        // SAFETY GATE 4: Concurrency App Lock
        using (var lockCmd = sqlConn.CreateCommand())
        {
            lockCmd.CommandText = @"
                DECLARE @res INT;
                EXEC @res = sp_getapplock @Resource = 'FaceStone_DbReset_Lock', @LockMode = 'Exclusive', @LockTimeout = 10000;
                SELECT @res;";
            var lockResult = Convert.ToInt32(await lockCmd.ExecuteScalarAsync(cts.Token));
            if (lockResult < 0)
            {
                logger.LogWarning("[DB RESET] Another process currently holds the database reset lock. Reset bypassed.");
                return;
            }
        }

        try
        {
            // SAFETY GATE 5: Ensure Journal Table and verify one-time execution
            using (var ensureJournalCmd = sqlConn.CreateCommand())
            {
                ensureJournalCmd.CommandText = $@"
                    IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = '{ExecutionJournalTable}')
                    BEGIN
                        CREATE TABLE [{ExecutionJournalTable}] (
                            [Id] INT IDENTITY(1,1) PRIMARY KEY,
                            [ExecutionToken] NVARCHAR(100) NOT NULL,
                            [ExecutedAtUtc] DATETIME2 NOT NULL,
                            [ExecutedByMachine] NVARCHAR(100) NOT NULL,
                            [TargetDatabase] NVARCHAR(100) NOT NULL,
                            [Status] NVARCHAR(50) NOT NULL,
                            [DeletedTablesCount] INT NOT NULL,
                            [ExecutionSummary] NVARCHAR(MAX) NULL
                        );
                    END";
                await ensureJournalCmd.ExecuteNonQueryAsync(cts.Token);
            }

            // Check if already completed
            using (var checkJournalCmd = sqlConn.CreateCommand())
            {
                checkJournalCmd.CommandText = $@"
                    SELECT COUNT(1) FROM [{ExecutionJournalTable}] 
                    WHERE [ExecutionToken] = @token AND [Status] = 'COMPLETED'";
                checkJournalCmd.Parameters.AddWithValue("@token", ExecutionToken);
                var completedCount = Convert.ToInt32(await checkJournalCmd.ExecuteScalarAsync(cts.Token));
                if (completedCount > 0)
                {
                    logger.LogInformation("[DB RESET SEALED] Production database reset with token '{Token}' was ALREADY executed previously. One-time lock permanently prevents re-execution.", ExecutionToken);
                    return;
                }
            }

            logger.LogInformation("[DB RESET EXECUTION] Starting comprehensive data purge of all application tables...");

            int affectedTablesCount = 0;
            var summaryList = new List<string>();

            // 1. Collect all non-system user application tables (preserving __EFMigrationsHistory and __DatabaseResetLog)
            var targetTables = new List<(string Schema, string Table)>();
            using (var getTablesCmd = sqlConn.CreateCommand())
            {
                getTablesCmd.CommandText = @"
                    SELECT s.name AS SchemaName, t.name AS TableName
                    FROM sys.tables t
                    JOIN sys.schemas s ON t.schema_id = s.schema_id
                    WHERE t.is_ms_shipped = 0 
                      AND t.name NOT LIKE '__%' 
                      AND t.name <> 'sysdiagrams'
                    ORDER BY t.name;";

                using var reader = await getTablesCmd.ExecuteReaderAsync(cts.Token);
                while (await reader.ReadAsync(cts.Token))
                {
                    targetTables.Add((reader.GetString(0), reader.GetString(1)));
                }
            }

            logger.LogInformation("[DB RESET] Found {Count} application tables to purge.", targetTables.Count);

            // 2. Disable Foreign Key Constraints across the database
            using (var disableFkCmd = sqlConn.CreateCommand())
            {
                disableFkCmd.CommandTimeout = 120;
                disableFkCmd.CommandText = @"
                    DECLARE @sql NVARCHAR(MAX) = N'';
                    SELECT @sql += N'ALTER TABLE ' + QUOTENAME(s.name) + N'.' + QUOTENAME(t.name) + N' NOCHECK CONSTRAINT ' + QUOTENAME(fk.name) + N';' + CHAR(13)
                    FROM sys.foreign_keys fk
                    JOIN sys.tables t ON fk.parent_object_id = t.object_id
                    JOIN sys.schemas s ON t.schema_id = s.schema_id;
                    IF @sql <> N'' EXEC sp_executesql @sql;";
                await disableFkCmd.ExecuteNonQueryAsync(cts.Token);
                logger.LogInformation("[DB RESET] Foreign key constraints temporarily disabled.");
            }

            // 3. Delete records from each application table
            foreach (var (schema, table) in targetTables)
            {
                using var delCmd = sqlConn.CreateCommand();
                delCmd.CommandTimeout = 120;
                delCmd.CommandText = $"DELETE FROM [{schema}].[{table}];";
                var rows = await delCmd.ExecuteNonQueryAsync(cts.Token);
                summaryList.Add($"{schema}.{table} ({rows} rows deleted)");
                affectedTablesCount++;
            }

            logger.LogInformation("[DB RESET] All records successfully deleted from {Count} tables.", affectedTablesCount);

            // 4. Reseed Identity Columns back to 0
            using (var reseedCmd = sqlConn.CreateCommand())
            {
                reseedCmd.CommandTimeout = 120;
                reseedCmd.CommandText = @"
                    DECLARE @reseedSql NVARCHAR(MAX) = N'';
                    SELECT @reseedSql += N'DBCC CHECKIDENT (''' + QUOTENAME(s.name) + N'.' + QUOTENAME(t.name) + N''', RESEED, 0);' + CHAR(13)
                    FROM sys.tables t
                    JOIN sys.schemas s ON t.schema_id = s.schema_id
                    JOIN sys.identity_columns c ON t.object_id = c.object_id
                    WHERE t.is_ms_shipped = 0 
                      AND t.name NOT LIKE '__%' 
                      AND t.name <> 'sysdiagrams';
                    IF @reseedSql <> N'' EXEC sp_executesql @reseedSql;";
                await reseedCmd.ExecuteNonQueryAsync(cts.Token);
                logger.LogInformation("[DB RESET] Identity seeds reseeded to 0.");
            }

            // 5. Re-enable Foreign Key Constraints
            using (var enableFkCmd = sqlConn.CreateCommand())
            {
                enableFkCmd.CommandTimeout = 120;
                enableFkCmd.CommandText = @"
                    DECLARE @chkSql NVARCHAR(MAX) = N'';
                    SELECT @chkSql += N'ALTER TABLE ' + QUOTENAME(s.name) + N'.' + QUOTENAME(t.name) + N' WITH CHECK CHECK CONSTRAINT ' + QUOTENAME(fk.name) + N';' + CHAR(13)
                    FROM sys.foreign_keys fk
                    JOIN sys.tables t ON fk.parent_object_id = t.object_id
                    JOIN sys.schemas s ON t.schema_id = s.schema_id;
                    IF @chkSql <> N'' EXEC sp_executesql @chkSql;";
                await enableFkCmd.ExecuteNonQueryAsync(cts.Token);
                logger.LogInformation("[DB RESET] Foreign key constraints re-enabled and verified.");
            }

            // 6. Record successful execution in Journal Table
            using (var logCmd = sqlConn.CreateCommand())
            {
                logCmd.CommandText = $@"
                    INSERT INTO [{ExecutionJournalTable}] 
                    ([ExecutionToken], [ExecutedAtUtc], [ExecutedByMachine], [TargetDatabase], [Status], [DeletedTablesCount], [ExecutionSummary])
                    VALUES 
                    (@token, GETUTCDATE(), @machine, @db, 'COMPLETED', @count, @summary);";
                logCmd.Parameters.AddWithValue("@token", ExecutionToken);
                logCmd.Parameters.AddWithValue("@machine", Environment.MachineName);
                logCmd.Parameters.AddWithValue("@db", sqlConn.Database);
                logCmd.Parameters.AddWithValue("@count", affectedTablesCount);
                logCmd.Parameters.AddWithValue("@summary", string.Join("; ", summaryList));
                await logCmd.ExecuteNonQueryAsync(cts.Token);
            }

            logger.LogInformation("==================================================================");
            logger.LogInformation("[DB RESET SUCCESS] Production database '{DbName}' successfully cleared!", sqlConn.Database);
            logger.LogInformation("[DB RESET SUCCESS] Total tables purged: {Count}", affectedTablesCount);
            logger.LogInformation("[DB RESET SUCCESS] All tables, schemas, columns, constraints and migrations preserved.");
            logger.LogInformation("==================================================================");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "[DB RESET FATAL ERROR] Failed during production database reset: {Message}", ex.Message);
            throw new InvalidOperationException($"Production database reset failed: {ex.Message}", ex);
        }
        finally
        {
            // Release App Lock
            try
            {
                using var relCmd = sqlConn.CreateCommand();
                relCmd.CommandText = "EXEC sp_releaseapplock @Resource = 'FaceStone_DbReset_Lock';";
                await relCmd.ExecuteNonQueryAsync(CancellationToken.None);
            }
            catch { }
        }
    }
}
