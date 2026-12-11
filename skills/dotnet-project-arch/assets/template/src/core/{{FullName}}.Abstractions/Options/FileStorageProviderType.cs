// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 文件存储配置中可指定的提供程序类型。
/// </summary>
public enum FileStorageProviderType
{
    /// <summary>
    /// 本地文件系统存储。
    /// </summary>
    Local = 1,

    /// <summary>
    /// MinIO 对象存储。
    /// </summary>
    MinIO = 2,

    /// <summary>
    /// Azure Blob Storage 对象存储。
    /// </summary>
    AzureBlob = 3
}
