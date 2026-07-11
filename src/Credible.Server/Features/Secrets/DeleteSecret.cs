using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Secrets;

public static class DeleteSecret
{
    public sealed class Handler : ICommandHandler<DeleteSecretRequest>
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

        public async Task HandleAsync(DeleteSecretRequest request, CancellationToken cancellationToken = default)
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var secret = await _dbContext
                             .Secrets
                             .Include(s => s.Folder)
                             .FindByUidAsync(request.Uid, cancellationToken)
                         ?? throw ApiException.NotFound();

            await _permissionService.RequireFolderPermissionAsync(secret.Folder.Uid, PermissionLevel.Write, cancellationToken);

            _dbContext.Secrets.Remove(secret);
            await _dbContext.SaveChangesAsync(CancellationToken.None);
        }
    }

    public sealed class RequestValidator : AbstractValidator<DeleteSecretRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
        }
    }
}
