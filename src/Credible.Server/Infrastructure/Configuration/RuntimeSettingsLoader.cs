using Credible.Server.DataAccess;
using Credible.Server.Features.Settings;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Infrastructure.Configuration;

/// <summary>
/// Reads the runtime settings from the database into <see cref="DatabaseConfigurationProvider"/>. Rows of settings
/// that aren't in <see cref="RuntimeSettingCatalog"/> are ignored.
/// </summary>
public sealed class RuntimeSettingsLoader
{
    private readonly ApplicationDbContext _dbContext;
    private readonly DatabaseConfigurationProvider _provider;

    public RuntimeSettingsLoader(ApplicationDbContext dbContext, DatabaseConfigurationProvider provider)
    {
        _dbContext = dbContext;
        _provider = provider;
    }

    /// <summary>
    /// Reads the settings and updates the configuration if they changed.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Whether the configuration changed.</returns>
    public async Task<bool> LoadAsync(CancellationToken cancellationToken = default)
    {
        var rows = await _dbContext.Settings.AsNoTracking().ToListAsync(cancellationToken);

        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            if (RuntimeSettingCatalog.Find(row.Key) is { } definition)
            {
                values[definition.Key] = definition.IsSensitive ? row.SensitiveValue : row.Value;
            }
        }

        return _provider.Set(values);
    }
}
