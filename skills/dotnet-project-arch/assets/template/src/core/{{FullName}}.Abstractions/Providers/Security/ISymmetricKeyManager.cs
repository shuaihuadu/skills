// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 提供由部署配置管理的版本化对称加密密钥。
/// </summary>
public interface ISymmetricKeyManager
{
    /// <summary>
    /// 获取用于新密文的活动密钥版本。
    /// </summary>
    string ActiveVersion { get; }

    /// <summary>
    /// 获取指定版本的密钥副本；版本不可用时拒绝操作。
    /// </summary>
    /// <param name="version">活动或历史密钥版本。</param>
    /// <returns>由调用方负责使用后清零的 32 字节密钥副本。</returns>
    byte[] GetKey(string version);
}
