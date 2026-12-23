using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Permissions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Environments;

/// <summary>
/// Moves an environment up or down in the list.
/// </summary>
public static class MoveEnvironment
{
    public sealed class Handler : ICommandHandler<MoveEnvironmentRequest>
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

        public async Task HandleAsync(MoveEnvironmentRequest request, CancellationToken cancellationToken = default)
        {
            await _permissionService.RequireAreaPermissionAsync(
                PermissionArea.Environments,
                PermissionLevel.Write,
                cancellationToken
            );

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var environments = await _dbContext.Environments.InOrder().ToListAsync(cancellationToken);
            var index = environments.FindIndex(e => e.Uid == request.Uid);
            if (index < 0)
            {
                throw ApiException.NotFound();
            }

            var environment = environments[index];
            environments.RemoveAt(index);
            // as long: the offset can be any int
            environments.Insert((int)Math.Clamp((long)index + request.Offset, 0, environments.Count), environment);

            // numbered anew, since deleted environments leave gaps and older ones can share a number; only those that
            // change are saved
            for (var i = 0; i < environments.Count; i++)
            {
                environments[i].SortOrder = i;
            }

            await _dbContext.SaveChangesAsync(CancellationToken.None);
        }
    }

    public sealed class RequestValidator : AbstractValidator<MoveEnvironmentRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
            RuleFor(x => x.Offset).NotEqual(0);
        }
    }
}
