using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Credible.Server.DataAccess.ProviderContexts;

public class SqlServerDbContext : ApplicationDbContext
{
    private readonly IOptions<DbOptions> _dbOptions;

    public SqlServerDbContext(DbContextOptions<SqlServerDbContext> options, IOptions<DbOptions> dbOptions)
        : base(options)
    {
        _dbOptions = dbOptions;
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.UseSqlServer(_dbOptions.Value.ConnectionString);
        base.OnConfiguring(optionsBuilder);
    }
}
