// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 使用独立的版本化密钥生成和验证消息认证值，用于检测数据篡改，不对数据加密。
/// </summary>
/// <remarks>
/// <para>当前实现使用 HMAC-SHA256。与普通哈希不同，能修改数据但不掌握密钥的一方无法为改动后的数据生成有效的认证值。</para>
/// <para>调用方决定要保护的字段及其规范编码，保存认证值和密钥版本，并在验证时根据可信上下文和当前数据重建消息。</para>
/// <para>当前用于保护角色及其菜单和权限授权。数据库初始化或迁移时验证已有角色，失败则中止，不会自动重新签名；这不是逐请求的授权检查。</para>
/// </remarks>
public interface IDataIntegrityProvider
{
    /// <summary>
    /// 获取用于新签名的活动密钥版本。
    /// </summary>
    string ActiveVersion { get; }

    /// <summary>
    /// 使用活动密钥签名；消息声明的版本与活动版本不一致时拒绝签名。
    /// </summary>
    /// <param name="message">包含用途及版本的规范消息字节。</param>
    /// <param name="keyVersion">消息中声明的密钥版本。</param>
    /// <returns>认证值。</returns>
    byte[] Sign(ReadOnlySpan<byte> message, string keyVersion);

    /// <summary>
    /// 使用保存的版本验证认证值，不回退到其他版本。
    /// </summary>
    /// <param name="message">从可信上下文和待验证数据重建的规范消息。</param>
    /// <param name="keyVersion">与认证值一同保存的密钥版本。</param>
    /// <param name="signature">保存的认证值。</param>
    /// <returns>版本可用且认证值匹配时为 true。</returns>
    bool Verify(ReadOnlySpan<byte> message, string keyVersion, ReadOnlySpan<byte> signature);
}
