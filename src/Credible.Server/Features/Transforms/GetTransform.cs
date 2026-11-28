using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Models;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Transforms;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Transforms;

public static class GetTransform
{
    public sealed class Handler : IRequestHandler<GetTransformRequest, GetTransformResponse>
    {
        private readonly IPermissionService _permissionService;
        private readonly ApplicationDbContext _dbContext;
        private readonly IFolderService _folderService;
        private readonly RequestValidator _validator;

        public Handler(
            IPermissionService permissionService,
            ApplicationDbContext dbContext,
            IFolderService folderService,
            RequestValidator validator
        )
        {
            _permissionService = permissionService;
            _dbContext = dbContext;
            _folderService = folderService;
            _validator = validator;
        }

        public async Task<GetTransformResponse> HandleAsync(
            GetTransformRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var data = await _dbContext
                .Transforms.Where(t => t.Uid == request.Uid)
                .Select(t => new
                {
                    t.Uid,
                    t.Name,
                    FolderUid = t.Folder.Uid,
                    Steps = t
                        .Steps.OrderBy(s => s.Order)
                        .ThenBy(s => s.Id)
                        .Select(s => new
                        {
                            s.Uid,
                            s.Type,
                            s.Name,
                            s.Options,
                        }),
                })
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw ApiException.NotFound();

            await _permissionService.RequireFolderPermissionAsync(
                data.FolderUid,
                PermissionLevel.Read,
                cancellationToken
            );

            var folder = await _folderService.GetFolderTreeAsync(data.FolderUid, cancellationToken);

            return new GetTransformResponse(
                data.Uid,
                data.Name,
                data.Steps.Select(step => new GetTransformResponse.TransformStep(
                        step.Uid,
                        step.Type,
                        step.Name,
                        Shared.DeserializeOptions(step.Options)
                    ))
                    .ToList(),
                data.FolderUid,
                folder?.GetItemPath(data.Name) ?? data.Name
            );
        }
    }

    public sealed class RequestValidator : AbstractValidator<GetTransformRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
        }
    }
}
