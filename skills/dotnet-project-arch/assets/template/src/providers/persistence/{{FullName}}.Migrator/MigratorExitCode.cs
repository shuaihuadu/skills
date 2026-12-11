// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Migrator;

/// <summary>
/// 保存数据库初始化的进程退出码。
/// </summary>
internal sealed class MigratorExitCode
{
    /// <summary>
    /// 获取进程退出码；初始化成功前默认为失败。
    /// </summary>
    public int Value { get; private set; } = 1;

    /// <summary>
    /// 将进程退出码标记为成功。
    /// </summary>
    public void MarkSucceeded()
    {
        this.Value = 0;
    }
}
