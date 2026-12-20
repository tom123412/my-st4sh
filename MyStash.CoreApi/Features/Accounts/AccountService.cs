using Microsoft.EntityFrameworkCore;
using MyStash.CoreApi.Data;
using MyStash.CoreApi.Features.Transactions;

namespace MyStash.CoreApi.Features.Accounts;

internal sealed class AccountService(MyStashDbContext dbContext) : IAccountService
{
    public IQueryable<AccountResponse> GetAll(string emailAddress)
    {
        return dbContext.Set<Account>()
            .AsNoTracking()
            .Where(account => dbContext.Set<UserEmail>().Any(userEmail =>
                userEmail.UserId == account.UserId && userEmail.Email == emailAddress))
            .Select(account => new AccountResponse
            {
                Id = account.Id,
                Name = account.Name,
                IsActive = account.IsActive,
                Balance = dbContext.Set<TransactionLedgerEntry>()
                    .Where(transaction => transaction.AccountId == account.Id)
                    .OrderByDescending(transaction => transaction.Date)
                    .ThenByDescending(transaction => transaction.Id)
                    .Select(transaction => transaction.Balance)
                    .FirstOrDefault()
            });
    }
}
