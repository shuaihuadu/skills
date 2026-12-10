// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

/// <summary>
/// 提供 <see cref="SampleEntity"/> 与领域模型 <see cref="Sample"/> 之间的映射扩展。
/// </summary>
internal static class SampleExtensions
{
    /// <summary>
    /// 将持久化实体转换为领域模型。
    /// </summary>
    /// <param name="entity">持久化实体。</param>
    /// <returns>对应的领域模型。</returns>
    internal static Sample ToModel(this SampleEntity entity)
    {
        return new Sample(
            entity.Id,
            entity.Code,
            entity.Name,
            entity.Description,
            entity.Status,
            entity.CreatedTime,
            entity.ModifiedTime);
    }

    /// <summary>
    /// 将领域模型转换为持久化实体。
    /// </summary>
    /// <param name="model">领域模型。</param>
    /// <returns>对应的持久化实体。</returns>
    internal static SampleEntity ToEntity(this Sample model)
    {
        return new SampleEntity
        {
            Id = model.Id,
            Code = model.Code,
            Name = model.Name,
            Description = model.Description,
            Status = model.Status,
            CreatedTime = model.CreatedTime,
            ModifiedTime = model.ModifiedTime
        };
    }
}
