using System.Globalization;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Encryption;
using Credible.Server.Infrastructure;
using Credible.Server.Infrastructure.Configuration;
using Credible.Server.Resources;
using Credible.Server.Services;
using Credible.Shared.Models.Settings;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Settings;

/// <summary>
/// Changes runtime settings. The new values are validated with the validators of their options class before they're
/// saved, so an invalid value can't keep the server from starting. Takes effect right away on this instance, and on
/// the others with their next refresh (<see cref="Jobs.RuntimeSettingsRefreshJob"/>).
/// </summary>
public static class UpdateRuntimeSettings
{
    public sealed class Handler : IRequestHandler<UpdateRuntimeSettingsRequest, RuntimeSettingsResponse>
    {
        private readonly IConfiguration _configuration;
        private readonly ApplicationDbContext _dbContext;
        private readonly ISecretProtector _protector;
        private readonly RuntimeSettingsLoader _loader;
        private readonly IPermissionService _permissionService;
        private readonly DatabaseConfigurationProvider _provider;
        private readonly IServiceProvider _services;
        private readonly RequestValidator _validator;

        /// <summary>
        /// Creates the handler.
        /// </summary>
        /// <param name="configuration">The configuration, with <paramref name="provider"/>.</param>
        /// <param name="provider">The provider of the database values.</param>
        /// <param name="loader">Reloads the provider after saving.</param>
        /// <param name="dbContext">The database.</param>
        /// <param name="protector">Encrypts the sensitive values.</param>
        /// <param name="permissionService">The permissions of the current user.</param>
        /// <param name="services">The services with the options validators.</param>
        /// <param name="validator">The request validator.</param>
        public Handler(
            IConfiguration configuration,
            DatabaseConfigurationProvider provider,
            RuntimeSettingsLoader loader,
            ApplicationDbContext dbContext,
            ISecretProtector protector,
            IPermissionService permissionService,
            IServiceProvider services,
            RequestValidator validator
        )
        {
            _configuration = configuration;
            _provider = provider;
            _loader = loader;
            _dbContext = dbContext;
            _protector = protector;
            _permissionService = permissionService;
            _services = services;
            _validator = validator;
        }

        public async Task<RuntimeSettingsResponse> HandleAsync(
            UpdateRuntimeSettingsRequest request,
            CancellationToken cancellationToken = default
        )
        {
            GetRuntimeSettings.RequireAdmin(_permissionService);

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var values = RuntimeSettingValues.Create(_configuration, _provider);
            var changes = new List<(RuntimeSettingDefinition Definition, string? Value)>();
            var errors = new List<string>();
            foreach (var change in request.Changes)
            {
                var definition = RuntimeSettingCatalog.Find(change.Key)!;
                if (values.GetCurrent(definition).Source == RuntimeSettingSource.Environment)
                {
                    errors.Add(
                        string.Format(CultureInfo.CurrentCulture, SettingsTexts.SetByEnvironment, definition.Name)
                    );
                    continue;
                }

                if (change.Value == null)
                {
                    changes.Add((definition, null));
                }
                else if (definition.TryNormalize(change.Value, out var normalized, out var error))
                {
                    changes.Add((definition, normalized));
                }
                else
                {
                    errors.Add(error!);
                }
            }

            if (errors.Count > 0)
            {
                throw ApiException.BadRequest(SettingsTexts.CantChange, errors.ToArray());
            }

            Validate(values, changes);
            await SaveAsync(changes, cancellationToken);
            await _loader.LoadAsync(cancellationToken);

            var updated = RuntimeSettingValues.Create(_configuration, _provider);
            return new RuntimeSettingsResponse(RuntimeSettingCatalog.All.Select(updated.Describe).ToList());
        }

        // validates the options of the changed groups as they'd be with the new values
        private void Validate(
            RuntimeSettingValues values,
            IReadOnlyList<(RuntimeSettingDefinition Definition, string? Value)> changes
        )
        {
            var overrides = changes.ToDictionary(
                c => c.Definition.Key,
                // a reset falls back to the configuration files; without a value there, to the built-in default
                c => c.Value ?? values.GetDefault(c.Definition)
            );
            var candidate = new ConfigurationBuilder()
                .AddConfiguration(_configuration, shouldDisposeConfiguration: false)
                .AddInMemoryCollection(overrides)
                .Build();

            var failures = changes
                .Select(c => c.Definition.Group)
                .Distinct()
                .SelectMany(g => g.Validate(candidate, _services))
                .ToArray();
            if (failures.Length > 0)
            {
                throw ApiException.BadRequest(SettingsTexts.Invalid, failures);
            }
        }

        private async Task SaveAsync(
            IReadOnlyList<(RuntimeSettingDefinition Definition, string? Value)> changes,
            CancellationToken cancellationToken
        )
        {
            var keys = changes.Select(c => c.Definition.Key).ToList();
            var rows = await _dbContext.Settings.Where(s => keys.Contains(s.Key)).ToListAsync(cancellationToken);

            foreach (var (definition, value) in changes)
            {
                var row = rows.FirstOrDefault(r => r.Key.Equals(definition.Key, StringComparison.OrdinalIgnoreCase));
                if (value == null)
                {
                    if (row != null)
                    {
                        _dbContext.Settings.Remove(row);
                    }

                    continue;
                }

                if (row == null)
                {
                    row = new SettingEntity { Key = definition.Key };
                    _dbContext.Settings.Add(row);
                }

                if (definition.IsSensitive)
                {
                    (row.KeyId, row.SensitiveValue) = _protector.ProtectText(
                        value,
                        ProtectionPurposes.Setting(row.Key)
                    );
                    row.Value = null;
                }
                else
                {
                    row.KeyId = null;
                    row.SensitiveValue = null;
                    row.Value = value;
                }
            }

            await _dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    public sealed class RequestValidator : AbstractValidator<UpdateRuntimeSettingsRequest>
    {
        public RequestValidator()
        {
            // a null Changes, change or key is refused when the JSON is bound (RequestJson)
            RuleFor(x => x.Changes).NotEmpty().WithMessage(_ => SettingsTexts.NothingToChange);
            RuleForEach(x => x.Changes)
                .Must(c => RuntimeSettingCatalog.Find(c.Key) != null)
                .WithMessage((_, c) => string.Format(CultureInfo.CurrentCulture, SettingsTexts.NotChangeable, c.Key));
            RuleFor(x => x.Changes)
                .Must(c => c.Select(x => x.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count() == c.Count)
                .WithMessage(_ => SettingsTexts.DuplicateChange);
        }
    }
}
