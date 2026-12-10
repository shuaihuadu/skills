namespace {{FullName}}.Persistence.EntityFramework;

/// <summary>
/// EF 持久化提供程序共用的配置键。
/// </summary>
public static class PersistenceConfigurationKeys
{
    /// <summary>
    /// 主数据库连接字符串的配置键。
    /// </summary>
    public const string ConnectionString = "ConnectionStrings:{{Product}}DbConnection";
}
