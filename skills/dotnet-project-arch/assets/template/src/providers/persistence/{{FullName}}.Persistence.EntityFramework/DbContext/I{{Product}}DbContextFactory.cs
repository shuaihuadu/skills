// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

/// <summary>
/// 定义持久化上下文的创建契约。
/// </summary>
public interface I{{Product}}DbContextFactory
{
    /// <summary>
    /// 创建新的持久化上下文。
    /// </summary>
    /// <returns>由调用方负责释放的新上下文。</returns>
    {{Product}}DbContext Build();
}
