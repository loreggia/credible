using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.Extensions.Options;

namespace Credible.Server.DataAccess.ProviderContexts;

public class SqliteDbContext : ApplicationDbContext
{
    private readonly IOptions<DbOptions> _dbOptions;

    public SqliteDbContext(DbContextOptions<SqliteDbContext> options, IOptions<DbOptions> dbOptions)
        : base(options)
    {
        _dbOptions = dbOptions;
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.UseSqlite(_dbOptions.Value.ConnectionString);
        base.OnConfiguring(optionsBuilder);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.UseCollation("NOCASE");
        base.OnModelCreating(builder);

        // SQLite does not have proper support for DateTimeOffset via Entity Framework Core, see the limitations
        // here: https://docs.microsoft.com/en-us/ef/core/providers/sqlite/limitations#query-limitations To work around this, when the Sqlite database
        // provider is used, all model properties of type DateTimeOffset use the DateTimeOffsetToBinaryConverter Based on:
        // https://github.com/aspnet/EntityFrameworkCore/issues/10784#issuecomment-415769754 This only supports millisecond precision, but should be
        // sufficient for most use cases.
        foreach (var entityType in builder.Model.GetEntityTypes())
        {
            var properties = entityType
                .ClrType
                .GetProperties()
                .Where(p => p.PropertyType == typeof(DateTimeOffset) || p.PropertyType == typeof(DateTimeOffset?));

            foreach (var property in properties)
            {
                builder
                    .Entity(entityType.Name)
                    .Property(property.Name)
                    .HasConversion(new DateTimeOffsetToBinaryConverter());
            }
        }
    }
}
