using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.UserGroups;
using FluentValidation;

namespace Credible.Server.Features.UserGroups;

public static class DeleteUserGroup
{
    public sealed class Handler : ICommandHandler<DeleteUserGroupRequest>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly RequestValidator _validator;

        public Handler(ApplicationDbContext dbContext, RequestValidator validator)
        {
            _dbContext = dbContext;
            _validator = validator;
        }

        public async Task HandleAsync(DeleteUserGroupRequest request, CancellationToken cancellationToken = default)
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var secret = await _dbContext.UserGroups.FindByUidAsync(request.Uid, cancellationToken)
                         ?? throw ApiException.NotFound();

            _dbContext.UserGroups.Remove(secret);
            await _dbContext.SaveChangesAsync(CancellationToken.None);
        }
    }

    public sealed class RequestValidator : AbstractValidator<DeleteUserGroupRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
        }
    }
}
