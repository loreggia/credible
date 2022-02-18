using Credible.Server.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Credible.Server.DataAccess.ProviderContexts
{
    public class PostgreSqlDbContext : ApplicationDbContext
    {
        private readonly IOptions<DbOptions> _dbOptions;

        public PostgreSqlDbContext(DbContextOptions<PostgreSqlDbContext> options, IClaimsPrincipalAccessor claimsPrincipalAccessor, IOptions<DbOptions> dbOptions)
            : base(options, claimsPrincipalAccessor)
        {
            _dbOptions = dbOptions;
        }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            optionsBuilder.UseNpgsql(_dbOptions.Value.ConnectionString);
            base.OnConfiguring(optionsBuilder);
        }
    }
}
