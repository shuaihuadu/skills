// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 提供管理仓储的事务入口。
/// </summary>
public interface IPersistenceProvider
{
    /// <summary>
    /// 在同一事务中执行操作；存在外层事务时加入该事务，由最外层决定是否提交。
    /// </summary>
    /// <param name="operation">顺序执行的仓储操作。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <typeparam name="TResult">操作结果类型。</typeparam>
    /// <returns>操作结果。加入外层事务时，返回结果不代表事务已提交。</returns>
    Task<TResult> ExecuteInTransactionAsync<TResult>(Func<Task<TResult>> operation, CancellationToken cancellationToken = default);
}
