// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 表示已领取的消息及其本次交付身份。
/// </summary>
/// <typeparam name="T">队列项的类型。</typeparam>
public sealed record QueueDelivery<T>
{
    /// <summary>
    /// 获取本次领取的消息。
    /// </summary>
    public required T Item { get; init; }

    /// <summary>
    /// 获取提供程序生成的非空交付凭据；调用者须原样传回，不得解析或使用业务 ID 替代。
    /// </summary>
    public required string Receipt { get; init; }

    /// <summary>
    /// 获取本次领取时的租约到期时间；续期后此快照不更新，实际有效性由提供程序判断。
    /// </summary>
    public required DateTimeOffset LeaseExpirationTime { get; init; }
}
