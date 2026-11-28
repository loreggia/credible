using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Transforms;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Transforms;

public static class DeleteTransform
{
    public sealed class Handler : ICommandHandler<DeleteTransformRequest>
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

        public async Task HandleAsync(DeleteTransformRequest request, CancellationToken cancellationToken = default)
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var entity = await _dbContext
                .Transforms.Include(t => t.Folder)
                .FindByUidAsync(request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            await _permissionService.RequireFolderPermissionAsync(
                entity.Folder.Uid,
                PermissionLevel.Write,
                cancellationToken
            );

            _dbContext.Transforms.Remove(entity);
            await _dbContext.SaveChangesAsync(CancellationToken.None);
        }
    }

    public sealed class RequestValidator : AbstractValidator<DeleteTransformRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
        }
    }
}
