using Credible.Server.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Credible.Server.DataAccess.ProviderContexts
{
    public class SqliteDbContext : ApplicationDbContext
    {
        private readonly IOptions<DbOptions> _dbOptions;

        public SqliteDbContext(DbContextOptions<SqliteDbContext> options, IClaimsPrincipalAccessor claimsPrincipalAccessor, IOptions<DbOptions> dbOptions)
            : base(options, claimsPrincipalAccessor)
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
}
