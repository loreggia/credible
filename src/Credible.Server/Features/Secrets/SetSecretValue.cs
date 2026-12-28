using System.Globalization;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Encryption;
using Credible.Server.Features.Folders;
using Credible.Server.Infrastructure;
using Credible.Server.Resources;
using Credible.Server.Services;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Credible.Server.Features.Secrets;

/// <summary>
/// Sets one value of a secret by its path, creating the secret (and its folders) if asked to: for pipelines that
/// store or rotate a value without reading and sending back all the others, as <see cref="UpdateSecret"/> needs.
/// </summary>
public static class SetSecretValue
{
    public sealed class Handler : IRequestHandler<SetSecretValueRequest, SetSecretValueResponse>
    {
        private readonly CreateFolder.Handler _createFolder;
        private readonly ApplicationDbContext _dbContext;
        private readonly IFolderService _folderService;
        private readonly IOptionsSnapshot<SecretsOptions> _options;
        private readonly IPermissionService _permissionService;
        private readonly ISecretProtector _protector;
        private readonly RequestValidator _validator;

        public Handler(
            ApplicationDbContext dbContext,
            IFolderService folderService,
            ISecretProtector protector,
            IOptionsSnapshot<SecretsOptions> options,
            IPermissionService permissionService,
            CreateFolder.Handler createFolder,
            RequestValidator validator
        )
        {
            _dbContext = dbContext;
            _folderService = folderService;
            _protector = protector;
            _options = options;
            _permissionService = permissionService;
            _createFolder = createFolder;
            _validator = validator;
        }

        public async Task<SetSecretValueResponse> HandleAsync(
            SetSecretValueRequest request,
            CancellationToken cancellationToken = default
        )
        {
            request = request with { Path = request.Path.Trim().Trim('/') };
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var names = request.Path.Split('/').Select(n => n.Trim()).ToArray();
            var secretName = names[^1];
            var folderUid = await FindFolderAsync(names[..^1], request.CreateFolders, cancellationToken);

            var access = await _permissionService.GetFolderAccessAsync(folderUid, cancellationToken);
            access.Require(PermissionLevel.Read);

            var environment = await FindEnvironmentAsync(request.Environment, cancellationToken);
            access.Require(PermissionLevel.Write, environment?.Uid, environment?.Name);

            var folder = await _dbContext.Folders.FirstAsync(f => f.Uid == folderUid, cancellationToken);
            var lower = secretName.ToLowerInvariant();
            var secret = await _dbContext
                .Secrets.Include(s => s.Values)
                .FirstOrDefaultAsync(s => s.FolderId == folder.Id && s.Name.ToLower() == lower, cancellationToken);

            var files = request.Files as IFormFileCollection;
            var created = secret == null;
            if (secret == null)
            {
                if (!request.Create)
                {
                    throw ApiException.NotFound(
                        string.Format(CultureInfo.CurrentCulture, SecretsTexts.NamedNotFound, request.Path)
                    );
                }

                // a new secret is a change of the folder, not only of an environment's value
                access.Require(PermissionLevel.Write);
                secret = new SecretEntity
                {
                    Folder = folder,
                    Name = secretName,
                    Kind = request.Kind ?? (files is { Count: > 0 } ? SecretKind.File : SecretKind.Value),
                };
                await _dbContext.Secrets.AddAsync(secret, cancellationToken);
            }
            else if (request.Kind != null && request.Kind != secret.Kind)
            {
                throw ApiException.Conflict(
                    string.Format(
                        CultureInfo.CurrentCulture,
                        secret.Kind == SecretKind.File ? SecretsTexts.IsFileNotValue : SecretsTexts.IsValueNotFile,
                        request.Path
                    )
                );
            }

            var value = await SecretValues.SetOneAsync(
                _dbContext,
                _protector,
                secret,
                environment,
                request.Value,
                files,
                request.ExpiresAt,
                _options.Value.MaxFileSize,
                cancellationToken
            );

            await _dbContext.SaveChangesAsync(CancellationToken.None);

            return new SetSecretValueResponse(secret.Uid, secret.Name, value.Version, created);
        }

        /// <summary>
        /// Finds the folder of the secret by the names on its path, creating the missing ones if asked to.
        /// </summary>
        private async Task<Guid> FindFolderAsync(
            string[] names,
            bool createFolders,
            CancellationToken cancellationToken
        )
        {
            var folder = await _folderService.GetFolderTreeAsync(Guid.Empty, cancellationToken)
                ?? throw ApiException.NotFound();

            Guid? parentUid = null;
            var path = "";
            for (var i = 0; i < names.Length; i++)
            {
                path = path.Length == 0 ? names[i] : $"{path}/{names[i]}";
                var child = folder?.Children.FirstOrDefault(f =>
                    string.Equals(f.Name, names[i], StringComparison.InvariantCultureIgnoreCase)
                );

                if (child != null)
                {
                    folder = child;
                    parentUid = child.Uid;
                    continue;
                }

                if (!createFolders)
                {
                    throw ApiException.NotFound(
                        string.Format(CultureInfo.CurrentCulture, FoldersTexts.NamedNotFound, path)
                    );
                }

                // checks Write on the parent (or on the Folders area for a top folder) itself
                var createdFolder = await _createFolder.HandleAsync(
                    new CreateFolderRequest(names[i], parentUid, null),
                    cancellationToken
                );
                parentUid = createdFolder.Uid;
                folder = null;
            }

            return parentUid!.Value;
        }

        private async Task<EnvironmentEntity?> FindEnvironmentAsync(string? name, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            var normalized = EnvironmentEntity.Normalize(name.Trim());
            return await _dbContext.Environments.FirstOrDefaultAsync(
                e => e.NormalizedName == normalized,
                cancellationToken
            )
                ?? throw ApiException.NotFound(
                    string.Format(CultureInfo.CurrentCulture, EnvironmentsTexts.NamedNotFound, name)
                );
        }
    }

    public sealed class RequestValidator : AbstractValidator<SetSecretValueRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Path)
                .NotEmpty()
                .Must(p => p.Contains('/'))
                .WithMessage(_ => SecretsTexts.PathWithoutFolder)
                .Must(p => p.Split('/').All(n => n.Trim().Length > 0))
                .WithMessage(_ => SecretsTexts.PathEmptyName);
            RuleFor(x => x.Kind).IsInEnum();
        }
    }
}
