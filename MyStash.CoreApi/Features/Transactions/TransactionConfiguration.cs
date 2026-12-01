using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyStash.CoreApi.Features.Accounts;

namespace MyStash.CoreApi.Features.Transactions;

internal sealed class CategoryTypeConfiguration : IEntityTypeConfiguration<CategoryType>
{
    void IEntityTypeConfiguration<CategoryType>.Configure(EntityTypeBuilder<CategoryType> builder)
    {
        builder.HasKey(p => p.Id);
    }
}

internal sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    void IEntityTypeConfiguration<Category>.Configure(EntityTypeBuilder<Category> builder)
    {
        builder.HasKey(p => p.Id);

        // Enforces the database FK constraint without needing a navigation property
        builder.HasOne<CategoryType>()
            .WithMany()
            .HasForeignKey(p => p.CategoryTypeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class TransactionConfiguration : IEntityTypeConfiguration<Transaction>
{
    void IEntityTypeConfiguration<Transaction>.Configure(EntityTypeBuilder<Transaction> builder)
    {
        builder.HasKey(p => p.Id);

        builder.ToTable(nameof(Transaction));

        builder.Property(t => t.Amount)
            .HasPrecision(18, 2);

        // Enforces the database FK constraint without needing a navigation property
        builder.HasOne<Category>()
            .WithMany()
            .HasForeignKey(p => p.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        // Enforces the database FK constraint without needing a navigation property
        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(p => p.AccountId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class TransactionLedgerEntryConfiguration : IEntityTypeConfiguration<TransactionLedgerEntry>
{
    void IEntityTypeConfiguration<TransactionLedgerEntry>.Configure(EntityTypeBuilder<TransactionLedgerEntry> builder)
    {
        builder.HasNoKey();
        builder.ToView("vw_TransactionLedger", "dbo");
        builder.Property(e => e.Amount).HasPrecision(18, 2);
        builder.Property(e => e.Balance).HasPrecision(18, 2);
    }
}
