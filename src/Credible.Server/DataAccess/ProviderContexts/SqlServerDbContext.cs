using Microsoft.EntityFrameworkCore;

namespace Credible.Server.DataAccess.ProviderContexts;

public class SqlServerDbContext : ApplicationDbContext
{
    private readonly IConfiguration _configuration;

    public SqlServerDbContext(DbContextOptions<SqlServerDbContext> options, IConfiguration configuration)
        : base(options)
    {
        _configuration = configuration;
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.UseSqlServer(_configuration.GetConnectionString("Database"));
        base.OnConfiguring(optionsBuilder);
    }
}
