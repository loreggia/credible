using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Permissions;
using FluentValidation;

namespace Credible.Server.Features.Environments;

public static class DeleteEnvironment
{
    public sealed class Handler : ICommandHandler<DeleteEnvironmentRequest>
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

        public async Task HandleAsync(DeleteEnvironmentRequest request, CancellationToken cancellationToken = default)
        {
            await _permissionService.RequireAreaPermissionAsync(
                PermissionArea.Environments,
                PermissionLevel.Write,
                cancellationToken
            );

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var entity = await _dbContext.Environments.FindByUidAsync(request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            // secret values can't be overridden per environment yet (#345); once they can, an environment that has
            // overrides is only deleted with request.Force, which deletes the overrides too

            _dbContext.Environments.Remove(entity);
            await _dbContext.SaveChangesAsync(CancellationToken.None);
        }
    }

    public sealed class RequestValidator : AbstractValidator<DeleteEnvironmentRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
        }
    }
}
