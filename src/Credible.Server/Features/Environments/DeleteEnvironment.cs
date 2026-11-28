using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Permissions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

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

            var overrides = await _dbContext
                .SecretValues.Where(v => v.EnvironmentId == entity.Id)
                .ToListAsync(cancellationToken);

            if (overrides.Count > 0 && !request.Force)
            {
                throw ApiException.Conflict(
                    $"The environment {entity.Name} has {overrides.Count} overridden secret value(s). Delete them too?"
                );
            }

            // removed through the change tracker rather than by the database's cascade, so each one is audited
            _dbContext.SecretValues.RemoveRange(overrides);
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
