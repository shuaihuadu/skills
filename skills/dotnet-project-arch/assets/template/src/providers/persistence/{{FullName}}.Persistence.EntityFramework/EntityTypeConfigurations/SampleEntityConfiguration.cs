// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

/// <summary>
/// 配置 <see cref="SampleEntity"/> 的表结构、列约束与索引。
/// </summary>
internal sealed class SampleEntityConfiguration : IEntityTypeConfiguration<SampleEntity>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<SampleEntity> builder)
    {
        builder.ToTable("samples", table => table.HasComment("示例资源记录表"));

        builder.HasKey(entity => entity.Id);

        builder.Property(entity => entity.Id)
            .IsRequired()
            .HasMaxLength(36);

        builder.Property(entity => entity.Code)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(entity => entity.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(entity => entity.Description)
            .HasMaxLength(1000);

        builder.Property(entity => entity.Status)
            .IsRequired()
            .HasMaxLength(16)
            .HasConversion<string>();

// {{#IF_TENANT}}
        builder.HasIndex(entity => new { entity.TenantId, entity.Code }).IsUnique();
        builder.HasIndex(entity => new { entity.TenantId, entity.CreatedTime, entity.Id });
// {{#ELSE_TENANT}}
        builder.HasIndex(entity => entity.Code).IsUnique();
        builder.HasIndex(entity => new { entity.CreatedTime, entity.Id });
// {{#ENDIF_TENANT}}
    }
}
