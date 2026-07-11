using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Users;
using FluentValidation;

namespace Credible.Server.Features.Users;

public static class DeleteUser
{
    public sealed class Handler : ICommandHandler<DeleteUserRequest>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly RequestValidator _validator;

        public Handler(ApplicationDbContext dbContext, RequestValidator validator)
        {
            _dbContext = dbContext;
            _validator = validator;
        }

        public async Task HandleAsync(DeleteUserRequest request, CancellationToken cancellationToken = default)
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var entity = await _dbContext.Users.FindByUidAsync(request.Uid, cancellationToken)
                         ?? throw ApiException.NotFound();

            _dbContext.Users.Remove(entity);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    public sealed class RequestValidator : AbstractValidator<DeleteUserRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
        }
    }
}
