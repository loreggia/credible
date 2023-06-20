using Credible.Server.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.Extensions.Options;

namespace Credible.Server.DataAccess.ProviderContexts;

public class PostgreSqlDbContext : ApplicationDbContext
{
    private readonly IOptions<DbOptions> _dbOptions;

    public PostgreSqlDbContext(DbContextOptions<PostgreSqlDbContext> options, IClaimsPrincipalAccessor claimsPrincipalAccessor, IOptions<DbOptions> dbOptions)
        : base(options, claimsPrincipalAccessor)
    {
        _dbOptions = dbOptions;
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        configurationBuilder
            .Properties<DateTimeOffset>()
            .HaveConversion<DateTimeOffsetConverter>();
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.UseNpgsql(_dbOptions.Value.ConnectionString);
        base.OnConfiguring(optionsBuilder);
    }

    private class DateTimeOffsetConverter : ValueConverter<DateTimeOffset, DateTimeOffset>
    {
        public DateTimeOffsetConverter()
            : base(d => d.ToOffset(TimeSpan.Zero), d => d)
        {
        }
    }
}
