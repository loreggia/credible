using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Clients;
using Credible.Shared.Models.Permissions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;

namespace Credible.Server.Features.Clients;

public static class DeleteClient
{
    public sealed class Handler : ICommandHandler<DeleteClientRequest>
    {
        private readonly IPermissionService _permissionService;
        private readonly IOpenIddictApplicationManager _applicationManager;
        private readonly RequestValidator _validator;
        private readonly ApplicationDbContext _dbContext;

        public Handler(
            IPermissionService permissionService,
            IOpenIddictApplicationManager applicationManager,
            RequestValidator validator,
            ApplicationDbContext dbContext
        )
        {
            _permissionService = permissionService;
            _applicationManager = applicationManager;
            _validator = validator;
            _dbContext = dbContext;
        }

        public async Task HandleAsync(DeleteClientRequest request, CancellationToken cancellationToken = default)
        {
            await _permissionService.RequireAreaPermissionAsync(
                PermissionArea.Clients,
                PermissionLevel.Write,
                cancellationToken
            );

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var app = await ClientKeys.FindClientAsync(_applicationManager, request.Id, cancellationToken);

            // one transaction: OpenIddict's store uses the same context and joins it
            await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

            // removed here rather than by the database's cascade, so the audit log records them
            var applicationId = await _applicationManager.GetIdAsync(app, cancellationToken);
            var credentials = await _dbContext
                .FederatedCredentials.Where(c => c.ApplicationId == applicationId)
                .ToListAsync(cancellationToken);
            if (credentials.Count > 0)
            {
                _dbContext.FederatedCredentials.RemoveRange(credentials);
                await _dbContext.SaveChangesAsync(cancellationToken);
            }

            await _applicationManager.DeleteAsync(app, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
    }

    public sealed class RequestValidator : AbstractValidator<DeleteClientRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
        }
    }
}
