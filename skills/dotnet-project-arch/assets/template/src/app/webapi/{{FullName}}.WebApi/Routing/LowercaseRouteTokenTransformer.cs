// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.WebApi;

/// <summary>
/// 将路径模板中 [controller] 和 [action] 替换出来的名称转为小写。
/// 例如 api/[controller] 中的 Providers 会变成 providers；路径里的 ID 和查询参数保持原样。
/// </summary>
public sealed class LowercaseRouteTokenTransformer : IOutboundParameterTransformer
{
    /// <inheritdoc />
    public string? TransformOutbound(object? value)
    {
        return value?.ToString()?.ToLowerInvariant();
    }
}
