using Microsoft.EntityFrameworkCore;
using MyStash.CoreApi.Data;
using MyStash.CoreApi.Features.Accounts;
using CreateTransactionRequestV1 = MyStash.CoreApi.Features.Transactions.V1.CreateTransactionRequest;
using CreateTransactionRequestV2 = MyStash.CoreApi.Features.Transactions.V1.CreateTransactionRequest;
using TransactionResponseV1 = MyStash.CoreApi.Features.Transactions.V1.TransactionResponse;
using TransactionResponseV2 = MyStash.CoreApi.Features.Transactions.V1.TransactionResponse;


namespace MyStash.CoreApi.Features.Transactions;

internal sealed class TransactionService(MyStashDbContext dbContext) : ITransactionService
{
    public IQueryable<TransactionResponseV2> GetAll(
        string emailAddress,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return
            from transaction in GetAccessibleTransactions(emailAddress).AsNoTracking()
            join category in dbContext.Set<Category>() on transaction.CategoryId equals category.Id
            join categoryType in dbContext.Set<CategoryType>() on category.CategoryTypeId equals categoryType.Id
            select new TransactionResponseV2
            {
                Id = transaction.Id,
                Date = transaction.Date,
                Amount = transaction.Amount,
                IsExempt = transaction.IsExempt,
                Balance = transaction.Balance,
                CategoryName = category.Name,
                CategoryTypeName = categoryType.Name,
                AccountId = transaction.AccountId
            };
    }

    public Task<TransactionResponseV2?> GetByIdAsync(
        int id,
        string emailAddress,
        CancellationToken cancellationToken)
    {
        return GetAll(emailAddress, cancellationToken)
            .SingleOrDefaultAsync(transaction => transaction.Id == id, cancellationToken);
    }

    public async Task<TransactionResponseV1?> CreateAsync(
        CreateTransactionRequestV1 request,
        string emailAddress,
        CancellationToken cancellationToken)
    {
        var canUseAccount = await GetAccessibleAccounts(emailAddress)
            .Where(account => account.Id == request.AccountId)
            .AnyAsync(cancellationToken);

        if (request.CategoryTypeName is not ("Debit" or "Credit"))
            return null;

        var categoryId = await
            (from category in dbContext.Set<Category>()
             join categoryType in dbContext.Set<CategoryType>()
                 on category.CategoryTypeId equals categoryType.Id
             where category.IsActive
                 && categoryType.Name == request.CategoryTypeName
                 && category.Name.Contains("Misc")
             select (int?)category.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (!canUseAccount || categoryId is null)
            return null;

        var transaction = new Transaction
        {
            Date = request.Date,
            Amount = request.Amount,
            IsExempt = request.IsExempt,
            CategoryId = categoryId.Value,
            AccountId = request.AccountId
        };

        dbContext.Set<Transaction>().Add(transaction);
        await dbContext.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(transaction.Id, emailAddress, cancellationToken);
    }

    public async Task<bool> DeleteAsync(
        int id,
        string emailAddress,
        CancellationToken cancellationToken)
    {
        var transactionLedger = await GetAccessibleTransactions(emailAddress)
            .Where(item => item.Id == id)
            .SingleOrDefaultAsync(cancellationToken);

        if (transactionLedger is null)
            return false;

        var transaction = await dbContext.Set<Transaction>()
            .Where(item => item.Id == transactionLedger.Id)
            .SingleAsync(cancellationToken);

        dbContext.Set<Transaction>().Remove(transaction);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    private IQueryable<Account> GetAccessibleAccounts(string emailAddress)
    {
        return dbContext.Set<Account>()
            .Where(account => dbContext.Set<UserEmail>().Any(userEmail =>
                userEmail.UserId == account.UserId && userEmail.Email == emailAddress));
    }

    private IQueryable<TransactionLedgerEntry> GetAccessibleTransactions(string emailAddress)
    {
        return
            from transaction in dbContext.Set<TransactionLedgerEntry>()
            join account in GetAccessibleAccounts(emailAddress)
                on transaction.AccountId equals account.Id
            select transaction;
    }
}
