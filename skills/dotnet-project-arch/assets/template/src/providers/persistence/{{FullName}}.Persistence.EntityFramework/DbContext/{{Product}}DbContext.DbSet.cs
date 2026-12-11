// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

public abstract partial class {{Product}}DbContext
{
    // 在此处声明业务实体的 internal virtual DbSet<TEntity> 属性。
// {{#IF_SAMPLE}}

    /// <summary>
    /// 获取或设置示例资源集合。
    /// </summary>
    internal virtual DbSet<SampleEntity> Samples { get; set; }
// {{#ENDIF_SAMPLE}}
}
