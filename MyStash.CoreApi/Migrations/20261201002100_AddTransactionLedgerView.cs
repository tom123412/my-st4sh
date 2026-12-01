using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyStash.CoreApi.Migrations;

/// <inheritdoc />
public partial class _20261201002100_AddTransactionLedgerView : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE OR ALTER VIEW dbo.vw_TransactionLedger AS
            SELECT 
                t.Id,
                Date,
                Amount,
                IsExempt,
                CategoryId,
                AccountId,
                SUM(
                    CASE
                        WHEN c.CategoryTypeId = 2 THEN t.Amount
                        WHEN c.CategoryTypeId = 1 THEN -t.Amount
                        ELSE 0
                    END
                ) OVER (
                    PARTITION BY AccountId 
                    ORDER BY Date ASC, t.Id ASC 
                    ROWS BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW
                ) AS Balance
            FROM [dbo].[Transaction] t
            LEFT JOIN [dbo].[Category] c ON t.CategoryId = c.Id;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP VIEW IF EXISTS dbo.vw_TransactionLedger;");
    }
}
