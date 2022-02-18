using Credible.Server.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Credible.Server.DataAccess.ProviderContexts
{
    public class SqlServerDbContext : ApplicationDbContext
    {
        private readonly IOptions<DbOptions> _dbOptions;

        public SqlServerDbContext(DbContextOptions<SqlServerDbContext> options, IClaimsPrincipalAccessor claimsPrincipalAccessor, IOptions<DbOptions> dbOptions)
            : base(options, claimsPrincipalAccessor)
        {
            _dbOptions = dbOptions;
        }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            optionsBuilder.UseSqlServer(_dbOptions.Value.ConnectionString);
            base.OnConfiguring(optionsBuilder);
        }
    }
}
