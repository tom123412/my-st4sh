using CreateTransactionRequestV2 = MyStash.CoreApi.Features.Transactions.V1.CreateTransactionRequest;
using TransactionResponseV2 = MyStash.CoreApi.Features.Transactions.V1.TransactionResponse;

namespace MyStash.CoreApi.Features.Transactions;

internal interface ITransactionService
{
    IQueryable<TransactionResponseV2> GetAll(
        string emailAddress,
        CancellationToken cancellationToken);

    Task<TransactionResponseV2?> GetByIdAsync(
        int id,
        string emailAddress,
        CancellationToken cancellationToken);

    Task<TransactionResponseV2?> CreateAsync(
        CreateTransactionRequestV2 request,
        string emailAddress,
        CancellationToken cancellationToken);

    Task<bool> DeleteAsync(
        int id,
        string emailAddress,
        CancellationToken cancellationToken);
}
