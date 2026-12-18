// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 表示通用异步队列消费 Worker 支持的消息类型。
/// </summary>
public enum QueueMessageType
{
    /// <summary>
    /// 应用自定义消息，由对应处理器解释载荷。
    /// </summary>
    Application = 1,
// {{#IF_SAMPLE}}

    /// <summary>示例资源的异步更新消息。</summary>
    SampleUpdate = 2,
// {{#ENDIF_SAMPLE}}
}
