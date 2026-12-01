using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MyStash.CoreApi.Data;

internal sealed class MyStashDbContext(DbContextOptions<MyStashDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MyStashDbContext).Assembly);
    }

    public async Task RunMultiTableMigrationAsync(IConfiguration config, ILogger logger, CancellationToken ct)
    {
        var sourceConnStr = config.GetConnectionString("LegacySourceDb");
        if (string.IsNullOrWhiteSpace(sourceConnStr)) return;

        // Ordered from root parent tables -> dependent child tables
        ITableDataMigrator[] migrators =
        [
            new SqlQueryTableMigrator(
                targetTable: "dbo.CategoryType",
                sourceSelectSql: """
                    SELECT Name
                    FROM dbo.CategoryTypes
                    """,
                targetColumns: ["Name"]),

            new SqlQueryTableMigrator(
                targetTable: "dbo.Category",
                sourceSelectSql: """
                    SELECT Name, IsActive, CategoryTypeId
                    FROM dbo.Categories
                    """,
                targetColumns: ["Name", "IsActive", "CategoryTypeId"]),

            new SqlQueryTableMigrator(
                targetTable: "dbo.Email",
                sourceSelectSql: """
                    SELECT Email, [User] as UserId
                    FROM dbo.Emails
                    WHERE [User] = 1
                    """,
                targetColumns: ["Email", "UserId"]),

            new SqlQueryTableMigrator(
                targetTable: "dbo.Account",
                sourceSelectSql: """
                    SELECT Name, IsActive, [User] as UserId
                    FROM dbo.Accounts
                    """,
                targetColumns: ["Name", "IsActive", "UserId"]),

            new SqlQueryTableMigrator(
                targetTable: "dbo.[Transaction]",
                sourceSelectSql: """
                    SELECT Date, Amount, IsExempt, CategoryId, AccountId
                    FROM dbo.Transactions
                    ORDER BY Date, RowIndex
                    """,
                targetColumns: ["Date", "Amount", "IsExempt", "CategoryId", "AccountId"]),
        ];

        var targetConnStr = Database.GetConnectionString()!;

        await using var sourceConn = new SqlConnection(sourceConnStr);
        await using var targetConn = new SqlConnection(targetConnStr);
        await sourceConn.OpenAsync(ct);
        await targetConn.OpenAsync(ct);

        // Wrap the entire multi-table copy in a single transaction
        await using var tx = (SqlTransaction)await targetConn.BeginTransactionAsync(ct);

        try
        {
            foreach (var migrator in migrators)
            {
                logger.MigrateOutput(migrator.TargetTable);
                await migrator.MigrateAsync(sourceConn, targetConn, tx, ct);
            }

            await tx.CommitAsync(ct);
            logger.LogInformation("Multi-table data migration completed successfully.");
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }
}

internal static partial class MigrateLog
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Migrating table {Table}...")]
    public static partial void MigrateOutput(this ILogger logger, string table);
}