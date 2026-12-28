using System.Globalization;
using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Resources;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Secrets;

/// <summary>
/// Moves a secret to another folder, renames it, or both: needs Write on its folder and on the folder it's moved to.
/// Its values and versions stay with it; paths that refer to it (manifests, transforms) have to be changed too.
/// </summary>
public static class MoveSecret
{
    public sealed class Handler : ICommandHandler<MoveSecretRequest>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IPermissionService _permissionService;
        private readonly RequestValidator _validator;

        public Handler(ApplicationDbContext dbContext, IPermissionService permissionService, RequestValidator validator)
        {
            _dbContext = dbContext;
            _permissionService = permissionService;
            _validator = validator;
        }

        public async Task HandleAsync(MoveSecretRequest request, CancellationToken cancellationToken = default)
        {
            request = request with { Name = request.Name?.Trim() };
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var secret = await _dbContext.Secrets.Include(s => s.Folder).FindByUidAsync(request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            await _permissionService.RequireFolderPermissionAsync(
                secret.Folder.Uid,
                PermissionLevel.Write,
                cancellationToken
            );

            var folder = secret.Folder;
            if (request.FolderUid is { } folderUid && folderUid != folder.Uid)
            {
                folder = await _dbContext.Folders.FirstOrDefaultAsync(f => f.Uid == folderUid, cancellationToken)
                    ?? throw ApiException.NotFound(
                        string.Format(CultureInfo.CurrentCulture, FoldersTexts.NamedNotFound, folderUid)
                    );
                await _permissionService.RequireFolderPermissionAsync(
                    folder.Uid,
                    PermissionLevel.Write,
                    cancellationToken
                );
            }

            var name = request.Name ?? secret.Name;
            await SecretNames.EnsureNameIsFreeAsync(_dbContext, folder.Id, name, secret.Id, cancellationToken);

            secret.Folder = folder;
            secret.FolderId = folder.Id;
            secret.Name = name;
            await _dbContext.SaveChangesAsync(CancellationToken.None);
        }
    }

    public sealed class RequestValidator : AbstractValidator<MoveSecretRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
            RuleFor(x => x.FolderUid).NotEqual(Guid.Empty);
            RuleFor(x => x).Must(x => x.FolderUid != null || x.Name != null).WithMessage(_ => SecretsTexts.MoveNothing);
            When(x => x.Name != null, () => SecretNames.AddRules(this, x => x.Name!));
        }
    }
}
