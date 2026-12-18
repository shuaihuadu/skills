// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 定义队列的生命周期、消息入队及领取后确认的可靠交付操作。
/// <para>消费流程为“入队、领取、业务处理、确认完成”。领取不表示处理完成，业务处理成功后才凭本次交付凭据确认；长时间处理可续期，需要重试或进入死信时可转入目标队列并结束原交付。</para>
/// <para>提供程序负责消息交付、待处理状态、租约维护、完成确认及消息转移，不执行业务处理；业务重试和死信决策由消费者所属的业务层负责。</para>
/// <para>未确认的消息必须按方法契约在租约过期后允许重新交付，包括消费者退出、处理失败或确认结果未知的情况。消息可能被处理多次，因此业务层必须保证重复处理不会产生重复业务效果；该模型不保证业务只执行一次，也不保证业务落库与队列确认处于同一事务。</para>
/// <para>确认完成表示结束对应交付，不要求底层立即物理删除消息。提供程序可以使用队列产品原生的确认机制，也可以适配消费进度提交等机制，但必须满足本接口对交付凭据、租约、批量结果及消息转移的具体契约，不能只保证方法签名相同。</para>
/// <para>底层产品缺少待处理状态时，提供程序可通过持久化待处理记录和恢复机制适配，但取出消息与保存待处理记录之间必须有可靠保障，不能留下进程退出就丢消息的窗口。禁止先删除消息，再仅靠进程内存等待处理完成；无法满足契约的产品或配置不能作为可靠交付实现使用。</para>
/// </summary>
/// <typeparam name="T">队列项的类型。</typeparam>
public interface IQueueProvider<T>
{
    /// <summary>
    /// 完成提供程序处理队列操作所需的准备工作。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>表示启动操作的任务。</returns>
    Task StartAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 停止队列提供程序并执行必要的资源清理。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>表示停止操作的任务。</returns>
    Task StopAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 将单个项目加入队列。
    /// </summary>
    /// <param name="item">要入队的项目。</param>
    /// <param name="queueName">队列名称；为 <see langword="null" /> 时使用默认队列。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>表示入队操作的任务。</returns>
    Task EnqueueAsync(T item, string? queueName = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 将多个项目加入同一队列。
    /// </summary>
    /// <param name="items">要入队的项目集合。</param>
    /// <param name="queueName">队列名称；为 <see langword="null" /> 时使用默认队列。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>表示批量入队操作的任务。</returns>
    Task EnqueueBatchAsync(IEnumerable<T> items, string? queueName = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 领取一条消息并取得本次交付凭据，处理成功后需要确认完成。
    /// </summary>
    /// <remarks>
    /// <para>交付凭据、租约、消息恢复及异常约定与 <see cref="ReceiveBatchAsync" /> 相同，领取数量固定为一条；领取不表示处理完成。</para>
    /// <para>没有可领取消息时最多等待指定时长；依赖故障和取消必须抛出异常，不得返回空结果。</para>
    /// </remarks>
    /// <param name="leaseDuration">本次交付的租约时长，必须大于零。</param>
    /// <param name="waitTimeout">没有可领取消息时的最长等待时长，必须非负；为零时不等待新消息。</param>
    /// <param name="queueName">队列名称；为 <see langword="null" /> 时使用默认队列。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>领取的消息；没有可领取消息且等待结束时为 <see langword="null" />。</returns>
    Task<QueueDelivery<T>?> ReceiveAsync(TimeSpan leaseDuration, TimeSpan waitTimeout, string? queueName = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 批量领取消息并取得本次交付凭据，处理成功后需要确认完成。
    /// </summary>
    /// <remarks>
    /// <para>领取范围包含新消息及租约已过期的未完成消息；领取不会将消息标记为完成。消息可能重复交付，业务处理需要幂等。</para>
    /// <para>每次重新领取必须使用新的凭据；旧凭据不能确认、续期或转移新交付。消费者身份及共享消费协调由提供程序管理。</para>
    /// <para>没有可领取消息时最多等待指定时长；依赖故障和取消必须抛出异常，不得当作空队列。取消或通信失败时已领取消息仍须在租约过期后可恢复。</para>
    /// </remarks>
    /// <param name="request">领取数量、租约时长及等待时长。</param>
    /// <param name="queueName">队列名称；为 <see langword="null" /> 时使用默认队列。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>领取的消息集合；没有可领取消息且等待结束时为空集合。</returns>
    Task<IReadOnlyCollection<QueueDelivery<T>>> ReceiveBatchAsync(QueueReceiveRequest request, string? queueName = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 凭本次交付凭据确认一条消息的业务处理已完成。
    /// </summary>
    /// <remarks>
    /// <para>有效交付、重复确认及异常约定与 <see cref="CompleteBatchAsync" /> 相同；失效或不属于源队列的凭据不得影响消息。</para>
    /// <para>依赖故障和取消抛出异常，结果未知时不得认定确认未提交；业务落库与队列确认不保证处于同一事务。</para>
    /// </remarks>
    /// <param name="receipt">本次交付凭据，必须非空。</param>
    /// <param name="queueName">源队列名称；为 <see langword="null" /> 时使用默认队列。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>本次确认成功时为 <see langword="true" />；未确认成功时为 <see langword="false" />，已完成凭据重复提交也可返回 <see langword="false" />。</returns>
    Task<bool> CompleteAsync(string receipt, string? queueName = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 凭本次交付凭据批量确认业务处理已完成。
    /// </summary>
    /// <remarks>
    /// <para>仅允许完成源队列中仍有效的交付；凭据失效或不属于该队列时不得影响消息。重复确认不得产生额外效果。</para>
    /// <para>批次可部分成功。返回集合仅包含确认成功的凭据，未返回的凭据不得视为成功；空输入返回空集合。</para>
    /// <para>依赖故障和取消抛出异常，异常前可能已有部分确认提交；确认完成不表示业务落库与队列确认处于同一事务。</para>
    /// </remarks>
    /// <param name="receipts">交付凭据集合；每个凭据必须非空，同一批次不得重复。</param>
    /// <param name="queueName">源队列名称；为 <see langword="null" /> 时使用默认队列。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>实际确认成功的凭据集合；已完成凭据重复提交可不包含在结果中。</returns>
    Task<IReadOnlyCollection<string>> CompleteBatchAsync(IReadOnlyCollection<string> receipts, string? queueName = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 延长一条仍有效的交付租约，供长时间处理的任务继续持有消息。
    /// </summary>
    /// <remarks>
    /// <para>续期时间、凭据有效性及异常约定与 <see cref="RenewBatchAsync" /> 相同；已过期或被重新领取的交付不得续期。</para>
    /// <para>返回失败时必须视为已失去交付所有权；依赖故障和取消抛出异常，结果未知时不得假定仍持有消息。</para>
    /// </remarks>
    /// <param name="receipt">本次交付凭据，必须非空。</param>
    /// <param name="leaseDuration">从本次续期起计算的租约时长，必须大于零。</param>
    /// <param name="queueName">源队列名称；为 <see langword="null" /> 时使用默认队列。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>本次续期成功时为 <see langword="true" />，否则为 <see langword="false" />。</returns>
    Task<bool> RenewAsync(string receipt, TimeSpan leaseDuration, string? queueName = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 批量延长仍有效的交付租约，供长时间处理的任务继续持有消息。
    /// </summary>
    /// <remarks>
    /// <para>成功续期的租约从提供程序处理续期的时间起延长指定时长，凭据保持不变。已过期或被重新领取的交付不得续期，也不能恢复旧消费者的所有权。</para>
    /// <para>返回集合仅包含续期成功的凭据，未返回的凭据必须视为已失去交付所有权；空输入返回空集合。</para>
    /// <para>依赖故障和取消抛出异常，异常前可能已有部分续期提交；不得在结果未知时假定仍持有消息。</para>
    /// </remarks>
    /// <param name="receipts">交付凭据集合；每个凭据必须非空，同一批次不得重复。</param>
    /// <param name="leaseDuration">从本次续期起计算的租约时长，必须大于零。</param>
    /// <param name="queueName">源队列名称；为 <see langword="null" /> 时使用默认队列。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>实际续期成功的凭据集合。</returns>
    Task<IReadOnlyCollection<string>> RenewBatchAsync(IReadOnlyCollection<string> receipts, TimeSpan leaseDuration, string? queueName = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 将一条消息转入目标队列，并结束对应的原交付。
    /// </summary>
    /// <remarks>
    /// <para>原子转移、重复提交及异常约定与 <see cref="TransferBatchAsync" /> 相同；目标入队与原交付结束必须原子完成，失效凭据不得投递目标消息。</para>
    /// <para>同一凭据重复提交不得重复投递，重试时必须保持目标队列和消息内容不变；依赖故障和取消抛出异常，不能据异常认定目标入队失败。</para>
    /// </remarks>
    /// <param name="transfer">包含本次交付凭据、目标队列和消息内容的转移项目。</param>
    /// <param name="queueName">源队列名称；为 <see langword="null" /> 时使用默认队列。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>本次转移成功时为 <see langword="true" />；未转移成功时为 <see langword="false" />，已转移凭据重复提交也可返回 <see langword="false" />。</returns>
    Task<bool> TransferAsync(QueueTransfer<T> transfer, string? queueName = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 批量将消息转入目标队列，并结束对应的原交付。
    /// </summary>
    /// <remarks>
    /// <para>每条消息的目标入队和原交付结束必须原子完成，不能先确认原交付再入队。转移未提交时原交付保持未完成，失效凭据不得投递目标消息。</para>
    /// <para>同一凭据重复提交不得重复投递目标消息；调用者重试时必须保持目标队列和消息内容不变。目标可为重试或死信队列，由业务层决定。</para>
    /// <para>整批不保证原子性，返回集合仅包含转移成功的凭据；空输入返回空集合。依赖故障和取消抛出异常，已提交部分不会回滚，不能据异常认定目标入队失败。</para>
    /// </remarks>
    /// <param name="transfers">转移项目集合；同一批次不得重复交付凭据。</param>
    /// <param name="queueName">源队列名称；为 <see langword="null" /> 时使用默认队列。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>实际转移成功的凭据集合；已转移凭据重复提交可不包含在结果中。</returns>
    Task<IReadOnlyCollection<string>> TransferBatchAsync(IReadOnlyCollection<QueueTransfer<T>> transfers, string? queueName = null, CancellationToken cancellationToken = default);
}
