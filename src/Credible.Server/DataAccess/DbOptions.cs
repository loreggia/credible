namespace Credible.Server.DataAccess;

public enum DbProviderType
{
    Sqlite,
    SqlServer,
    PostgreSql,
}

public class DbOptions
{
    public const string Section = "Credible:Database";

    [Required]
    public DbProviderType Provider { get; set; } = DbProviderType.Sqlite;
}
