using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Permissions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Environments;

public static class CreateEnvironment
{
    public sealed class Handler : IRequestHandler<CreateEnvironmentRequest, CreateEnvironmentResponse>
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

        public async Task<CreateEnvironmentResponse> HandleAsync(
            CreateEnvironmentRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _permissionService.RequireAreaPermissionAsync(
                PermissionArea.Environments,
                PermissionLevel.Write,
                cancellationToken
            );

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            await UpdateEnvironment.EnsureNameIsFreeAsync(_dbContext, request.Name, null, cancellationToken);

            var lastSortOrder = await _dbContext.Environments.MaxAsync(e => (int?)e.SortOrder, cancellationToken) ?? -1;

            var entity = new EnvironmentEntity
            {
                Name = request.Name,
                NormalizedName = EnvironmentEntity.Normalize(request.Name),
                Description = request.Description,
                SortOrder = lastSortOrder + 1,
            };

            await _dbContext.Environments.AddAsync(entity, cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);

            return new CreateEnvironmentResponse(entity.Uid, entity.Name);
        }
    }

    public sealed class RequestValidator : AbstractValidator<CreateEnvironmentRequest>
    {
        public RequestValidator()
        {
            UpdateEnvironment.AddRules(this, x => x.Name, x => x.Description);
        }
    }
}
