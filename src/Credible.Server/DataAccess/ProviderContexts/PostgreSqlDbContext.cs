using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Credible.Server.DataAccess.ProviderContexts;

public class PostgreSqlDbContext : ApplicationDbContext
{
    private readonly IConfiguration _configuration;

    public PostgreSqlDbContext(DbContextOptions<PostgreSqlDbContext> options, IConfiguration configuration)
        : base(options)
    {
        _configuration = configuration;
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
        optionsBuilder.UseNpgsql(_configuration.GetConnectionString("Database"));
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
