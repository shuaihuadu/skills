namespace {{FullName}}.Persistence.EntityFramework.Tests;

internal sealed class ExtensionsTestDbContext(SqliteConnection connection) : DbContext
{
    /// <inheritdoc />
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder.UseSqlite(connection).UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking);

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.Entity<ExtensionsTestEntity>().Property(entity => entity.Tags).HasJsonConversion();

    internal static SqliteConnection OpenDatabase(params ExtensionsTestEntity[] entities)
    {
        SqliteConnection connection = new("Data Source=:memory:");
        try
        {
            connection.Open();
            using ExtensionsTestDbContext context = new(connection);
            context.Database.EnsureCreated();
            context.AddRange(entities);
            context.SaveChanges();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }
}