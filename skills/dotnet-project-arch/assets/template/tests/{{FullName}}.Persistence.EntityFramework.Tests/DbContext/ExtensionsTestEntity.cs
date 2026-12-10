namespace {{FullName}}.Persistence.EntityFramework.Tests;

internal sealed class ExtensionsTestEntity
{
    public string Id { get; set; } = string.Empty;

    public string TenantId { get; set; } = string.Empty;

    public string Creator { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public int Rank { get; set; }

    public List<string> Tags { get; set; } = [];
}