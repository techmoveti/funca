namespace Funca.Abstractions.Data;

public delegate Task TransactionCallBack(CancellationToken cancellationToken);

public delegate ValueTask<Result<T>> TransactionCallBack<T>(CancellationToken cancellationToken);

public interface IDataContext
{
    Task ExecuteTransactionAsync(
        TransactionCallBack callback,
        CancellationToken cancellationToken = default);

    /// <summary>
    ///     Executa o callback numa transação e confirma somente quando o resultado é sucesso. Em falha, desfaz a
    ///     transação e devolve os erros. Se já houver uma transação ativa, participa dela sem confirmar.
    /// </summary>
    ValueTask<Result<T>> ExecuteTransactionAsync<T>(
        TransactionCallBack<T> callback,
        CancellationToken cancellationToken = default);
}
