using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.UserGroups;
using FluentValidation;
using MediatR;

namespace Credible.Server.Features.UserGroups;

public static class DeleteUserGroup
{
    public sealed class Handler : IRequestHandler<DeleteUserGroupRequest>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<Unit> Handle(DeleteUserGroupRequest request, CancellationToken cancellationToken)
        {
            var secret = await _dbContext.UserGroups.FindByUidAsync(request.Uid, cancellationToken)
                         ?? throw ApiException.NotFound();

            _dbContext.UserGroups.Remove(secret);
            await _dbContext.SaveChangesAsync(CancellationToken.None);

            return Unit.Value;
        }
    }

    public sealed class Validator : AbstractValidator<DeleteUserGroupRequest>
    {
        public Validator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
        }
    }
}
