using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Encryption;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Credible.Server.Features.Secrets;

public static class UpdateSecret
{
    public sealed class Handler : ICommandHandler<UpdateSecretRequest>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly ISecretProtector _protector;
        private readonly IOptionsSnapshot<SecretsOptions> _options;
        private readonly IPermissionService _permissionService;
        private readonly RequestValidator _validator;

        public Handler(
            ApplicationDbContext dbContext,
            ISecretProtector protector,
            IOptionsSnapshot<SecretsOptions> options,
            IPermissionService permissionService,
            RequestValidator validator
        )
        {
            _dbContext = dbContext;
            _protector = protector;
            _options = options;
            _permissionService = permissionService;
            _validator = validator;
        }

        public async Task HandleAsync(UpdateSecretRequest request, CancellationToken cancellationToken = default)
        {
            request = request with { Name = request.Name.Trim() };
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var query = await _dbContext
                .Secrets.Include(s => s.Values)
                .Select(s => new { Secret = s, FolderUid = s.Folder.Uid })
                .FirstOrDefaultAsync(x => x.Secret.Uid == request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            // a permission limited to environments can only change those environments' overrides, so what's needed
            // is checked against what changed
            var access = await _permissionService.GetFolderAccessAsync(query.FolderUid, cancellationToken);
            access.Require(PermissionLevel.Read);

            var secret = query.Secret;
            if (secret.Name != request.Name)
            {
                access.Require(PermissionLevel.Write);
                await SecretNames.EnsureNameIsFreeAsync(
                    _dbContext,
                    secret.FolderId,
                    request.Name,
                    secret.Id,
                    cancellationToken
                );
            }

            secret.Name = request.Name;

            var environments = await LoadEnvironmentsAsync(secret, request.Overrides, cancellationToken);

            await SecretValues.SetAsync(
                _dbContext,
                _protector,
                secret,
                request.Value,
                request.ExpiresAt,
                await KeepHiddenAsync(secret, request.Overrides, access, environments, cancellationToken),
                request.Files as IFormFileCollection,
                _options.Value.MaxFileSize,
                cancellationToken
            );

            RequireWriteForChanges(access, environments);

            await _dbContext.SaveChangesAsync(CancellationToken.None);
        }

        /// <summary>
        /// Adds the overrides of the environments the caller can't read to the wanted ones, unchanged: the caller
        /// doesn't see them (see <see cref="GetSecret"/>), so they're kept rather than removed.
        /// </summary>
        private async Task<List<SecretValueOverride>?> KeepHiddenAsync(
            SecretEntity secret,
            IEnumerable<SecretValueOverride>? overrides,
            FolderAccess access,
            Dictionary<long, (Guid Uid, string Name)> environments,
            CancellationToken cancellationToken
        )
        {
            if (overrides == null)
            {
                return null;
            }

            var wanted = overrides.ToList();
            foreach (var value in secret.Values.Where(v => v.EnvironmentId != null))
            {
                var uid = environments[value.EnvironmentId!.Value].Uid;
                if (!access.CanRead(uid) && wanted.All(o => o.EnvironmentUid != uid))
                {
                    // a file secret's file isn't uploaded again, so it's kept
                    var text = await _protector.UnprotectTextAsync(
                        value.KeyId,
                        value.Value,
                        ProtectionPurposes.SecretValue(secret.Uid, uid),
                        cancellationToken
                    );
                    wanted.Add(new SecretValueOverride(uid, text, value.ExpiresAt));
                }
            }

            return wanted;
        }

        /// <summary>
        /// Loads the uid and name of the secret's environments and of the requested ones, by id.
        /// </summary>
        private async Task<Dictionary<long, (Guid Uid, string Name)>> LoadEnvironmentsAsync(
            SecretEntity secret,
            IEnumerable<SecretValueOverride>? overrides,
            CancellationToken cancellationToken
        )
        {
            var ids = secret.Values.Select(v => v.EnvironmentId).OfType<long>().ToList();
            var uids = overrides?.Select(o => o.EnvironmentUid).ToList() ?? [];
            var environments = await _dbContext
                .Environments.Where(e => ids.Contains(e.Id) || uids.Contains(e.Uid))
                .Select(e => new
                {
                    e.Id,
                    e.Uid,
                    e.Name,
                })
                .ToListAsync(cancellationToken);
            return environments.ToDictionary(e => e.Id, e => (e.Uid, e.Name));
        }

        /// <summary>
        /// Checks that the caller may write every value that was added, changed or removed: the default value needs
        /// Write on the folder, an override Write for its environment.
        /// </summary>
        private void RequireWriteForChanges(FolderAccess access, Dictionary<long, (Guid Uid, string Name)> environments)
        {
            var changed = _dbContext
                .ChangeTracker.Entries<SecretValueEntity>()
                .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                .Select(e => e.Entity.EnvironmentId)
                .Distinct();

            foreach (var environmentId in changed)
            {
                if (environmentId is { } id && environments.TryGetValue(id, out var environment))
                {
                    access.Require(PermissionLevel.Write, environment.Uid, environment.Name);
                }
                else
                {
                    access.Require(PermissionLevel.Write);
                }
            }
        }
    }

    public sealed class RequestValidator : AbstractValidator<UpdateSecretRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
            SecretNames.AddRules(this, x => x.Name);
            SecretValues.AddRules(this, x => x.Overrides);
        }
    }
}
