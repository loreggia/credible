using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Transforms;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Transforms;

public static class UpdateTransform
{
    public sealed class Handler : IRequestHandler<UpdateTransformRequest, UpdateTransformResponse>
    {
        private readonly IPermissionService _permissionService;
        private readonly ApplicationDbContext _dbContext;
        private readonly RequestValidator _validator;

        public Handler(IPermissionService permissionService, ApplicationDbContext dbContext, RequestValidator validator)
        {
            _permissionService = permissionService;
            _dbContext = dbContext;
            _validator = validator;
        }

        public async Task<UpdateTransformResponse> HandleAsync(
            UpdateTransformRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var entity = await _dbContext
                .Transforms.Include(t => t.Steps)
                .Include(t => t.Folder)
                .FindByUidAsync(request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            await _permissionService.RequireFolderPermissionAsync(
                entity.Folder.Uid,
                PermissionLevel.Write,
                cancellationToken
            );

            await TransformNames.EnsureNameIsFreeAsync(
                _dbContext,
                entity.FolderId,
                request.Name,
                entity.Id,
                cancellationToken
            );

            entity.Name = request.Name;

            // delete removed steps
            entity.Steps.RemoveAll(s => request.Steps.All(rs => rs.Uid != s.Uid));

            // update existing and add new steps; they run in the order of the request
            var existingSteps = entity.Steps.ToDictionary(s => s.Uid);
            var order = 0;

            foreach (var requestStep in request.Steps)
            {
                if (requestStep.Uid is not { } uid || !existingSteps.TryGetValue(uid, out var step))
                {
                    step = new TransformStepEntity();
                    entity.Steps.Add(step);
                }

                step.Name = requestStep.Name;
                step.Type = requestStep.Type;
                step.Options = Shared.SerializeOptions(requestStep.Options);
                step.Order = order++;
            }

            await _dbContext.SaveChangesAsync(CancellationToken.None);

            return new UpdateTransformResponse(entity.Uid, entity.Name);
        }
    }

    public sealed class RequestValidator : AbstractValidator<UpdateTransformRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
            TransformNames.AddRules(this, x => x.Name);
        }
    }
}
