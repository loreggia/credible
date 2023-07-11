using Microsoft.EntityFrameworkCore;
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
    }
}
