using System.Globalization;
using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Resources;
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

            // a permission limited to this environment alone would count for every environment without it, so it's
            // deleted with the environment; one limited to others too only loses this one
            var limited = await _dbContext
                .PermissionEnvironments.Where(e => e.EnvironmentId == entity.Id)
                .Include(e => e.Permission)
                    .ThenInclude(p => p.Environments)
                .ToListAsync(cancellationToken);
            var permissions = limited.Select(e => e.Permission).Where(p => p.Environments.Count == 1).ToList();

            if ((overrides.Count > 0 || permissions.Count > 0) && !request.Force)
            {
                throw ApiException.Conflict(
                    (overrides.Count, permissions.Count) switch
                    {
                        (_, 0) => string.Format(
                            CultureInfo.CurrentCulture,
                            EnvironmentsTexts.DeleteOverrides,
                            entity.Name,
                            overrides.Count
                        ),
                        (0, _) => string.Format(
                            CultureInfo.CurrentCulture,
                            EnvironmentsTexts.DeletePermissions,
                            entity.Name,
                            permissions.Count
                        ),
                        _ => string.Format(
                            CultureInfo.CurrentCulture,
                            EnvironmentsTexts.DeleteOverridesAndPermissions,
                            entity.Name,
                            overrides.Count,
                            permissions.Count
                        ),
                    }
                );
            }

            // removed through the change tracker rather than by the database's cascade, so each one is audited
            _dbContext.SecretValues.RemoveRange(overrides);
            _dbContext.PermissionEnvironments.RemoveRange(limited);
            _dbContext.Permissions.RemoveRange(permissions);
            _dbContext.Environments.Remove(entity);
            await _dbContext.SaveChangesAsync(CancellationToken.None);

            if (limited.Count > 0)
            {
                await _permissionService.RefreshCacheAsync();
            }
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
