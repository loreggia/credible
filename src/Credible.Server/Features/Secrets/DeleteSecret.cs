using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Secrets;

public static class DeleteSecret
{
    public sealed class Handler : IRequestHandler<DeleteSecretRequest>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IPermissionService _permissionService;

        public Handler(ApplicationDbContext dbContext, IPermissionService permissionService)
        {
            _dbContext = dbContext;
            _permissionService = permissionService;
        }

        public async Task<Unit> Handle(DeleteSecretRequest request, CancellationToken cancellationToken)
        {
            var secret = await _dbContext
                             .Secrets
                             .Include(s => s.Folder)
                             .FindByUidAsync(request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            await _permissionService.RequireFolderPermissionAsync(secret.Folder.Uid, PermissionLevel.Write, cancellationToken);

            _dbContext.Secrets.Remove(secret);
            await _dbContext.SaveChangesAsync(CancellationToken.None);

            return Unit.Value;
        }
    }

    public sealed class Validator : AbstractValidator<DeleteSecretRequest>
    {
        public Validator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
        }
    }
}
