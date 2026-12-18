// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

/// <inheritdoc />
public sealed class EntityFrameworkPersistenceProvider : IPersistenceProvider
{
    /// <inheritdoc />
    public Task<TResult> ExecuteInTransactionAsync<TResult>(Func<Task<TResult>> operation, CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(operation, Transaction.Current?.IsolationLevel ?? IsolationLevel.ReadCommitted, cancellationToken);
    }

    /// <inheritdoc />
    public Task<TResult> ExecuteInSerializableTransactionAsync<TResult>(Func<Task<TResult>> operation, CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(operation, IsolationLevel.Serializable, cancellationToken);
    }

    /// <summary>
    /// 创建或加入指定隔离级别的事务，只有操作正常完成且未取消时才声明本层允许提交。
    /// </summary>
    /// <param name="operation">在事务内顺序执行的操作。</param>
    /// <param name="isolationLevel">要求的隔离级别；加入外层事务时必须与其一致，不会修改外层事务的隔离级别。</param>
    /// <param name="cancellationToken">执行前及声明本层完成前检查的取消令牌。</param>
    /// <typeparam name="TResult">操作结果类型。</typeparam>
    /// <returns>操作结果；加入外层事务时不代表最终提交成功。</returns>
    private static async Task<TResult> ExecuteAsync<TResult>(Func<Task<TResult>> operation, IsolationLevel isolationLevel, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        cancellationToken.ThrowIfCancellationRequested();

        TransactionOptions transactionOptions = new()
        {
            IsolationLevel = isolationLevel,
            Timeout = TransactionManager.DefaultTimeout,
        };

        // Required 让嵌套调用共享外层事务；启用异步流动，确保 await 后的仓储操作仍能加入同一事务。
        using TransactionScope scope = new(
            TransactionScopeOption.Required,
            transactionOptions,
            TransactionScopeAsyncFlowOption.Enabled);

        TResult result = await operation().ConfigureAwait(false);

        cancellationToken.ThrowIfCancellationRequested();
        // Complete 只是本层同意提交；最外层作用域释放时才提交，异常路径未调用它就不能提交。
        scope.Complete();

        return result;
    }

    private static int GetSkipCount(int pageNumber, int pageSize)
    {
        return (pageNumber - 1) * pageSize;
    }
}
