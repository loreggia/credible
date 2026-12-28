using Credible.Server.Infrastructure;
using Credible.Server.Infrastructure.Configuration;
using Credible.Server.Resources;
using Credible.Server.Services;
using Credible.Shared.Models.Settings;

namespace Credible.Server.Features.Settings;

/// <summary>
/// Gets the settings administrators can change at runtime, with their values and where these come from. Only
/// administrators can see them.
/// </summary>
public static class GetRuntimeSettings
{
    internal static void RequireAdmin(IPermissionService permissionService)
    {
        if (!permissionService.IsAdmin)
        {
            throw ApiException.Forbidden(SettingsTexts.ManageForbidden);
        }
    }

    public sealed class Handler : IRequestHandler<RuntimeSettingsResponse>
    {
        private readonly IConfiguration _configuration;
        private readonly IPermissionService _permissionService;
        private readonly DatabaseConfigurationProvider _provider;

        /// <summary>
        /// Creates the handler.
        /// </summary>
        /// <param name="configuration">The configuration, with <paramref name="provider"/>.</param>
        /// <param name="provider">The provider of the database values.</param>
        /// <param name="permissionService">The permissions of the current user.</param>
        public Handler(
            IConfiguration configuration,
            DatabaseConfigurationProvider provider,
            IPermissionService permissionService
        )
        {
            _configuration = configuration;
            _provider = provider;
            _permissionService = permissionService;
        }

        public Task<RuntimeSettingsResponse> HandleAsync(CancellationToken cancellationToken = default)
        {
            RequireAdmin(_permissionService);

            var values = RuntimeSettingValues.Create(_configuration, _provider);
            var settings = RuntimeSettingCatalog.All.Select(values.Describe).ToList();
            return Task.FromResult(new RuntimeSettingsResponse(settings));
        }
    }
}

/// <summary>
/// Finds where the values of the runtime settings come from, by asking the configuration providers in order of
/// precedence: those after the <see cref="DatabaseConfigurationProvider"/> (environment variables, command line) pin a
/// value, those before it are the configuration files.
/// </summary>
internal sealed class RuntimeSettingValues
{
    private readonly int _databaseIndex;
    private readonly IReadOnlyList<IConfigurationProvider> _providers;

    private RuntimeSettingValues(IReadOnlyList<IConfigurationProvider> providers, int databaseIndex)
    {
        _providers = providers;
        _databaseIndex = databaseIndex;
    }

    public static RuntimeSettingValues Create(IConfiguration configuration, DatabaseConfigurationProvider provider)
    {
        var root =
            configuration as IConfigurationRoot
            ?? throw new InvalidOperationException("The configuration has to be a configuration root.");
        var providers = root.Providers.ToList();
        var index = providers.IndexOf(provider);
        if (index < 0)
        {
            throw new InvalidOperationException("The runtime settings provider isn't part of the configuration.");
        }

        return new RuntimeSettingValues(providers, index);
    }

    /// <summary>
    /// The current value of a setting and where it comes from.
    /// </summary>
    public (string? Value, RuntimeSettingSource Source) GetCurrent(RuntimeSettingDefinition definition)
    {
        for (var i = _providers.Count - 1; i >= 0; i--)
        {
            if (_providers[i].TryGet(definition.Key, out var value))
            {
                var source =
                    i == _databaseIndex ? RuntimeSettingSource.Database
                    : i > _databaseIndex ? RuntimeSettingSource.Environment
                    : RuntimeSettingSource.File;
                return (value, source);
            }
        }

        return (definition.GetDefault(), RuntimeSettingSource.Default);
    }

    /// <summary>
    /// The value a setting has without its database value: from the configuration files, or the built-in default.
    /// </summary>
    public string? GetDefault(RuntimeSettingDefinition definition)
    {
        for (var i = _databaseIndex - 1; i >= 0; i--)
        {
            if (_providers[i].TryGet(definition.Key, out var value))
            {
                return value;
            }
        }

        return definition.GetDefault();
    }

    public RuntimeSetting Describe(RuntimeSettingDefinition definition)
    {
        var (value, source) = GetCurrent(definition);
        var sensitive = definition.IsSensitive;
        return new RuntimeSetting(
            definition.Key,
            definition.Group.Name,
            definition.Name,
            definition.Description,
            definition.Type
        )
        {
            AppliesWhen = definition.AppliesWhen,
            Choices = definition.Choices,
            DefaultValue = sensitive ? null : Normalize(definition, GetDefault(definition)),
            HasValue = !string.IsNullOrEmpty(value),
            IsSensitive = sensitive,
            RequiresRestart = definition.RequiresRestart,
            Source = source,
            Value = sensitive ? null : Normalize(definition, value),
        };
    }

    // shows values from the files as they're stored, e.g. "false" for "False"
    private static string? Normalize(RuntimeSettingDefinition definition, string? value) =>
        value != null && definition.TryNormalize(value, out var normalized, out _) ? normalized : value;
}
