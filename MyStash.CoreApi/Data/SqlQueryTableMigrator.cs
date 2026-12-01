using Microsoft.Data.SqlClient;

namespace MyStash.CoreApi.Data;

public interface ITableDataMigrator
{
    string TargetTable { get; }
    Task MigrateAsync(SqlConnection sourceConn, SqlConnection targetConn, SqlTransaction targetTx, CancellationToken ct);
}

internal sealed class SqlQueryTableMigrator(string targetTable, string sourceSelectSql, string[] targetColumns) : ITableDataMigrator
{
    string ITableDataMigrator.TargetTable => targetTable;

    async Task ITableDataMigrator.MigrateAsync(SqlConnection sourceConn, SqlConnection targetConn, SqlTransaction targetTx,
        CancellationToken ct)
    {
        // 1. Skip if this table was already populated
        await using var checkCmd = new SqlCommand($"SELECT TOP 1 1 FROM {targetTable}", targetConn, targetTx);
        if (await checkCmd.ExecuteScalarAsync(ct) is not null) return;

        // 2. Stream transformed rows from source Azure SQL DB
        await using var readCmd = new SqlCommand(sourceSelectSql, sourceConn);
        readCmd.CommandTimeout = 300;
        await using var reader = await readCmd.ExecuteReaderAsync(ct);

        var options = SqlBulkCopyOptions.Default;

        using var bulkCopy = new SqlBulkCopy(targetConn, options, targetTx)
        {
            DestinationTableName = targetTable,
            BatchSize = 5000,
            BulkCopyTimeout = 300
        };

        foreach (var col in targetColumns)
        {
            bulkCopy.ColumnMappings.Add(col, col);
        }

        await bulkCopy.WriteToServerAsync(reader, ct);
    }
}
