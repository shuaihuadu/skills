// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Security;

/// <summary>
/// 保存从配置加载的版本化密钥，供加密和完整性签名实现按版本取用。
/// </summary>
/// <param name="activeVersion">用于新加密或新签名的密钥版本。</param>
/// <param name="keys">以版本为键的已解码密钥集合，包含当前版本和配置中保留的历史版本。</param>
/// <remarks>
/// 加密与完整性签名从各自的配置节加载独立实例。当前版本用于写入新数据，
/// 保留的历史版本用于按原版本解密或验签。实例不会自动重载配置，也不执行密码学运算。
/// </remarks>
internal sealed class ConfigurationKeySet(string activeVersion, Dictionary<string, byte[]> keys)
{
    /// <summary>
    /// 密钥解码后的固定字节数。
    /// </summary>
    internal const int KeySize = 32;

    /// <summary>
    /// 获取用于新加密或新签名的密钥版本。
    /// </summary>
    internal string ActiveVersion => activeVersion;

    /// <summary>
    /// 按版本精确查找密钥，不回退到当前版本。
    /// </summary>
    /// <param name="version">要查找的版本标识，按序号规则区分大小写。</param>
    /// <returns>密钥字节的只读视图；未配置该版本时返回空视图。</returns>
    internal ReadOnlySpan<byte> GetKey(string version) => keys.TryGetValue(version, out byte[]? key) ? key : [];

    /// <summary>
    /// 读取并校验配置中的当前密钥版本和版本化密钥，生成供运行时查找的快照。
    /// </summary>
    /// <param name="section">密钥配置节，其中 <c>ActiveVersion</c> 指定当前版本，<c>Keys</c> 以版本为键存放 Base64 编码的密钥。</param>
    /// <param name="masterKeyConfiguration">用于读取 <c>{{ProductUpper}}_MASTER_KEY</c> 的配置源；为 null 时仅从 <c>Keys</c> 读取密钥。</param>
    /// <returns>包含当前版本及所有已配置版本的密钥集合。</returns>
    /// <exception cref="InvalidOperationException">版本缺失、无效或重复，当前版本没有对应密钥，或密钥缺失、不是有效的 Base64 或解码后不是 32 字节。</exception>
    /// <remarks>
    /// 提供主密钥配置源时，<c>{{ProductUpper}}_MASTER_KEY</c> 必须有效，并绑定到 <c>ActiveVersion</c>；
    /// 此时 <c>Keys</c> 不得再次配置同一版本。版本必须包含非空白字符，且长度不得超过 128 个字符。
    /// 加载失败时清零本次已解码的密钥缓冲区，并将异常向上传递，不返回部分结果。
    /// </remarks>
    internal static ConfigurationKeySet Read(IConfigurationSection section, IConfiguration? masterKeyConfiguration = null)
    {
        string? activeVersion = section["ActiveVersion"];
        if (!IsValidVersion(activeVersion))
        {
            throw new InvalidOperationException($"{section.Path}:ActiveVersion must specify a nonblank key version of at most 128 characters.");
        }

        Dictionary<string, byte[]> keys = [with(StringComparer.Ordinal)];
        try
        {
            if (masterKeyConfiguration is not null)
            {
                keys.Add(activeVersion!, Decode(masterKeyConfiguration["{{ProductUpper}}_MASTER_KEY"], "{{ProductUpper}}_MASTER_KEY"));
            }

            foreach (IConfigurationSection entry in section.GetSection("Keys").GetChildren())
            {
                if (!IsValidVersion(entry.Key) || keys.ContainsKey(entry.Key))
                {
                    throw new InvalidOperationException($"{section.Path}:Keys contains an invalid or duplicate key version.");
                }

                keys.Add(entry.Key, Decode(entry.Value, $"{section.Path}:Keys"));
            }

            if (!keys.ContainsKey(activeVersion!))
            {
                throw new InvalidOperationException($"The active key version for {section.Path} is not configured.");
            }

            return new ConfigurationKeySet(activeVersion!, keys);
        }
        catch
        {
            foreach (byte[] key in keys.Values)
            {
                CryptographicOperations.ZeroMemory(key);
            }

            throw;
        }
    }

    /// <summary>
    /// 判断版本标识是否满足密钥配置约束。
    /// </summary>
    /// <param name="version">待检查的版本标识，可为 null。</param>
    /// <returns>包含非空白字符且长度不超过 128 个字符时为 true，否则为 false。</returns>
    private static bool IsValidVersion([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] string? version) =>
        !string.IsNullOrWhiteSpace(version) && version.Length <= 128;

    /// <summary>
    /// 将配置值解码为固定长度的密钥；失败时先清零解码缓冲区。
    /// </summary>
    /// <param name="value">Base64 编码的密钥；为 null 表示该配置值缺失。</param>
    /// <param name="source">用于错误诊断的配置项名称或节路径，不包含密钥内容。</param>
    /// <returns>解码后的密钥字节数组。</returns>
    /// <exception cref="InvalidOperationException">密钥缺失、不是有效的 Base64 或解码后不是 32 字节。</exception>
    private static byte[] Decode(string? value, string source)
    {
        byte[] key = new byte[KeySize];
        if (value is not null && Convert.TryFromBase64String(value, key, out int length) && length == key.Length)
        {
            return key;
        }

        CryptographicOperations.ZeroMemory(key);
        throw new InvalidOperationException($"{source} must supply a 32-byte key in Base64.");
    }
}
