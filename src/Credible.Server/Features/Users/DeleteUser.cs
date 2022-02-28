using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Users;
using FluentValidation;
using MediatR;

namespace Credible.Server.Features.Users;

public static class DeleteUser
{
    public sealed class Handler : IRequestHandler<DeleteUserRequest>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<Unit> Handle(DeleteUserRequest request, CancellationToken cancellationToken)
        {
            var entity = await _dbContext.Users.FindByUidAsync(request.Uid, cancellationToken)
                         ?? throw ApiException.NotFound();

            _dbContext.Users.Remove(entity);
            await _dbContext.SaveChangesAsync(cancellationToken);

            return Unit.Value;
        }
    }

    public sealed class Validator : AbstractValidator<DeleteUserRequest>
    {
        public Validator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
        }
    }
}
