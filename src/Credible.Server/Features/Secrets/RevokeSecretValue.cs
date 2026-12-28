using System.Globalization;
using Credible.Server.Authentication;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Server.Resources;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Secrets;

/// <summary>
/// Revokes the current version of a secret's default value or of one override. It's recorded with the value's version,
/// so the history shows it, and audited as a change of the value.
/// </summary>
public static class RevokeSecretValue
{
    public sealed class Handler : ICommandHandler<RevokeSecretValueRequest>
    {
        private readonly IClaimsPrincipalAccessor _claimsPrincipalAccessor;
        private readonly ApplicationDbContext _dbContext;
        private readonly IPermissionService _permissionService;
        private readonly ISecretValueResolver _resolver;
        private readonly RequestValidator _validator;

        public Handler(
            ApplicationDbContext dbContext,
            IPermissionService permissionService,
            ISecretValueResolver resolver,
            IClaimsPrincipalAccessor claimsPrincipalAccessor,
            RequestValidator validator
        )
        {
            _dbContext = dbContext;
            _permissionService = permissionService;
            _resolver = resolver;
            _claimsPrincipalAccessor = claimsPrincipalAccessor;
            _validator = validator;
        }

        public async Task HandleAsync(RevokeSecretValueRequest request, CancellationToken cancellationToken = default)
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var (value, version) = await SecretRevocations.FindCurrentAsync(
                _dbContext,
                _permissionService,
                _resolver,
                request.SecretUid,
                request.Environment,
                cancellationToken
            );

            if (value.RevokedAt != null)
            {
                throw ApiException.Conflict(SecretsTexts.AlreadyRevoked);
            }

            var revokedAt = DateTimeOffset.UtcNow;
            var revokedBy = _claimsPrincipalAccessor.ClaimsPrincipal.Identity?.Name ?? "Unknown user";
            var reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
            (value.RevokedAt, value.RevokedBy, value.RevocationReason) = (revokedAt, revokedBy, reason);
            if (version != null)
            {
                (version.RevokedAt, version.RevokedBy, version.RevocationReason) = (revokedAt, revokedBy, reason);
            }

            await _dbContext.SaveChangesAsync(CancellationToken.None);
        }
    }

    public sealed class RequestValidator : AbstractValidator<RevokeSecretValueRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.SecretUid).NotEqual(Guid.Empty);
            RuleFor(x => x.Reason).MaximumLength(1000);
        }
    }
}

/// <summary>
/// Undoes the revocation of a secret's default value or of one override.
/// </summary>
public static class UnrevokeSecretValue
{
    public sealed class Handler : ICommandHandler<UnrevokeSecretValueRequest>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IPermissionService _permissionService;
        private readonly ISecretValueResolver _resolver;
        private readonly RequestValidator _validator;

        public Handler(
            ApplicationDbContext dbContext,
            IPermissionService permissionService,
            ISecretValueResolver resolver,
            RequestValidator validator
        )
        {
            _dbContext = dbContext;
            _permissionService = permissionService;
            _resolver = resolver;
            _validator = validator;
        }

        public async Task HandleAsync(UnrevokeSecretValueRequest request, CancellationToken cancellationToken = default)
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var (value, version) = await SecretRevocations.FindCurrentAsync(
                _dbContext,
                _permissionService,
                _resolver,
                request.SecretUid,
                request.Environment,
                cancellationToken
            );

            if (value.RevokedAt == null)
            {
                throw ApiException.Conflict(SecretsTexts.NotRevoked);
            }

            SecretRevocations.Clear(value);
            if (version != null)
            {
                (version.RevokedAt, version.RevokedBy, version.RevocationReason) = (null, null, null);
            }

            await _dbContext.SaveChangesAsync(CancellationToken.None);
        }
    }

    public sealed class RequestValidator : AbstractValidator<UnrevokeSecretValueRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.SecretUid).NotEqual(Guid.Empty);
        }
    }
}

/// <summary>
/// Helpers for revoked secret values.
/// </summary>
internal static class SecretRevocations
{
    /// <summary>
    /// Gets a value's revocation for a response, or null if it isn't revoked.
    /// </summary>
    /// <param name="revokedAt">When it was revoked.</param>
    /// <param name="revokedBy">Who revoked it.</param>
    /// <param name="reason">Why.</param>
    public static SecretRevocation? Of(DateTimeOffset? revokedAt, string? revokedBy, string? reason) =>
        revokedAt is { } at ? new SecretRevocation(at, revokedBy ?? "Unknown user", reason) : null;

    /// <summary>
    /// Undoes a value's revocation, e.g. because a new value is set.
    /// </summary>
    /// <param name="value">The value.</param>
    public static void Clear(SecretValueEntity value)
    {
        value.RevokedAt = null;
        value.RevokedBy = null;
        value.RevocationReason = null;
    }

    /// <summary>
    /// Finds the current value of a secret's default or of one override, with its version, for a change that needs
    /// Write permission on the secret's folder.
    /// </summary>
    /// <param name="dbContext">The database context.</param>
    /// <param name="permissionService">Checks the permission.</param>
    /// <param name="resolver">Finds the environment.</param>
    /// <param name="secretUid">The secret.</param>
    /// <param name="environment">The environment of the override, by name; null for the default value.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <exception cref="ApiException">Not found: there's no such secret or value.</exception>
    public static async Task<(SecretValueEntity Value, SecretValueVersionEntity? Version)> FindCurrentAsync(
        ApplicationDbContext dbContext,
        IPermissionService permissionService,
        ISecretValueResolver resolver,
        Guid secretUid,
        string? environment,
        CancellationToken cancellationToken
    )
    {
        var secret = await dbContext
            .Secrets.Where(s => s.Uid == secretUid)
            .Select(s => new
            {
                s.Id,
                s.Name,
                FolderUid = s.Folder.Uid,
            })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw ApiException.NotFound(SecretsTexts.NotFound);

        var access = await permissionService.GetFolderAccessAsync(secret.FolderUid, cancellationToken);
        access.Require(PermissionLevel.Read);

        var environmentEntity = await resolver.FindEnvironmentAsync(environment, cancellationToken);
        access.Require(PermissionLevel.Write, environmentEntity?.Uid, environmentEntity?.Name);
        var environmentId = environmentEntity?.Id;
        var value = await dbContext.SecretValues.FirstOrDefaultAsync(
            v => v.SecretId == secret.Id && v.EnvironmentId == environmentId,
            cancellationToken
        )
            ?? throw ApiException.NotFound(
                environmentEntity == null
                    ? string.Format(CultureInfo.CurrentCulture, SecretsTexts.NoDefaultValue, secret.Name)
                    : string.Format(
                        CultureInfo.CurrentCulture,
                        SecretsTexts.NoValueFor,
                        secret.Name,
                        environmentEntity.Name
                    )
            );

        var version = await dbContext.SecretValueVersions.FirstOrDefaultAsync(
            v => v.SecretId == secret.Id && v.EnvironmentId == environmentId && v.Version == value.Version,
            cancellationToken
        );

        return (value, version);
    }
}
