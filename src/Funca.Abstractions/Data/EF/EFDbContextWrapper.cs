namespace Funca.Abstractions.Data.EF;

public abstract class EFDbContextWrapper : DbContext, IDataContext
{
    protected EFDbContextWrapper()
    {
    }

    protected EFDbContextWrapper(DbContextOptions options) : base(options)
    {
    }

    public async Task ExecuteTransactionAsync(
        TransactionCallBack callback,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(callback);

        if (Database.CurrentTransaction is not null)
            throw new InvalidOperationException(
                "Já existe uma transação ativa neste contexto.");

        await using var transaction =
            await Database.BeginTransactionAsync(cancellationToken);

        await callback(cancellationToken);

        await SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async ValueTask<Result<T>> ExecuteTransactionAsync<T>(
        TransactionCallBack<T> callback,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(callback);

        if (Database.CurrentTransaction is not null)
            return await callback(cancellationToken);

        await using var transaction =
            await Database.BeginTransactionAsync(cancellationToken);

        var result = await callback(cancellationToken);

        if (!result.IsOk(out _))
        {
            await transaction.RollbackAsync(cancellationToken);

            return result;
        }

        await SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return result;
    }
}