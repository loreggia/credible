using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Credible.Server.DataAccess.ProviderContexts;

public class SqliteDbContext : ApplicationDbContext
{
    private readonly IConfiguration _configuration;

    public SqliteDbContext(DbContextOptions<SqliteDbContext> options, IConfiguration configuration)
        : base(options)
    {
        _configuration = configuration;
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        // tests pass their own (in-memory) connection
        if (!optionsBuilder.IsConfigured)
        {
            optionsBuilder.UseSqlite(_configuration.GetConnectionString("Database"));
        }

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
        // The converter is set via the model metadata instead of builder.Entity(...), because calling builder.Entity on an owned
        // type (e.g. Identity's IdentityPasskeyData) would turn it into a regular entity type that requires a key.
        foreach (var entityType in builder.Model.GetEntityTypes())
        {
            var properties = entityType
                .GetProperties()
                .Where(p => p.ClrType == typeof(DateTimeOffset) || p.ClrType == typeof(DateTimeOffset?));

            foreach (var property in properties)
            {
                property.SetValueConverter(new DateTimeOffsetToBinaryConverter());
            }
        }
    }
}
