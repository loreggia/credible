namespace Credible.Server.DataAccess
{
    public enum DbProviderType
    {
        Sqlite,
        SqlServer,
        PostgreSql
    }

    public class DbOptions
    {
        public const string Section = "Credible:Database";

        public DbOptions()
        {
            ConnectionString = "Data Source=./data/ApplicationDbContext.db";
            Provider = DbProviderType.Sqlite;
        }

        [Required]
        public string ConnectionString { get; set; }

        [Required]
        public DbProviderType Provider { get; set; }
    }
}
