// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 提供管理仓储的事务入口，让参与同一数据库事务的修改一起成功或一起撤销。
/// </summary>
/// <remarks>
/// 普通事务主要防止操作只完成一半；可串行化事务还保护“先检查、再修改”的过程，防止并发操作破坏检查所依据的条件。
/// 事务只约束实际加入它的数据库操作，不能撤销 Redis 写入、HTTP 请求等外部操作。
/// </remarks>
public interface IPersistenceProvider
{
    /// <summary>
    /// 在普通事务中执行一组仓储操作，避免部分数据库修改成功、其余修改失败。
    /// </summary>
    /// <remarks>
    /// <para>例如，创建登录绑定和更新账号必须一起成功；任一步抛出异常，就不能只保留其中一部分修改。</para>
    /// <para>没有外层事务时使用 ReadCommitted（已提交读），不读取其他事务尚未提交的数据，但不保证两次读取之间数据没有被别人修改，也不保证“先检查、再修改”的并发安全。</para>
    /// <para>已有外层事务时加入它并沿用其隔离级别，由最外层决定最终提交；本方法不会降低外层事务的隔离级别。操作异常、取消或提交失败会向调用者传播，不自动重试。</para>
    /// </remarks>
    /// <param name="operation">在事务内顺序执行的仓储操作；调用下游方法时仍需传递取消令牌，不应在其中执行无法随数据库回滚的外部操作。</param>
    /// <param name="cancellationToken">取消令牌，在执行操作前及准备完成事务前检查；操作内部的取消由调用者传递给下游方法。</param>
    /// <typeparam name="TResult">操作结果类型。</typeparam>
    /// <returns>操作结果。新建事务时成功返回表示事务已提交；加入外层事务时，成功返回只表示本次操作完成，不代表外层事务已提交。</returns>
    Task<TResult> ExecuteInTransactionAsync<TResult>(Func<Task<TResult>> operation, CancellationToken cancellationToken = default);

    /// <summary>
    /// 在可串行化事务中执行一组仓储操作，既避免只完成一半，也防止并发操作让“先检查、再修改”的结果互相矛盾。
    /// </summary>
    /// <remarks>
    /// <para>例如，一个操作检查“没有登录绑定”后修改登录配置，另一个操作同时创建绑定；相关读取和写入都应放在各自的可串行化事务中，避免两边都成功却留下不一致的数据。</para>
    /// <para>Serializable（可串行化）要求成功提交的事务结果等价于某种先后执行的顺序，并不是让所有请求排队，也不是全局锁。数据库无法满足该要求时，可能拒绝其中一个事务。</para>
    /// <para>已有外层事务时只能加入相同的 Serializable 隔离级别；隔离级别不匹配会失败，不会偷偷升级外层事务。最终提交仍由最外层决定。</para>
    /// <para>并发冲突、操作异常、取消及提交失败会向调用者传播，不自动重试；需要重试时必须重新执行完整的读取、检查和写入，不能只重试最后一次写入。仅需一组修改一起成功时优先使用普通事务。</para>
    /// </remarks>
    /// <param name="operation">在事务内顺序执行的完整读取、业务检查和写入；决定写入结果的读取不能提前放到事务外，调用下游方法时仍需传递取消令牌。</param>
    /// <param name="cancellationToken">取消令牌，在执行操作前及准备完成事务前检查；操作内部的取消由调用者传递给下游方法。</param>
    /// <typeparam name="TResult">操作结果类型。</typeparam>
    /// <returns>操作结果。新建事务时成功返回表示事务已提交；加入外层事务时，成功返回只表示本次操作完成，不代表外层事务已提交。</returns>
    Task<TResult> ExecuteInSerializableTransactionAsync<TResult>(Func<Task<TResult>> operation, CancellationToken cancellationToken = default);
}
