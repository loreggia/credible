using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Transforms;
using FluentValidation;

namespace Credible.Server.Features.Transforms;

public static class DeleteTransform
{
    public sealed class Handler : ICommandHandler<DeleteTransformRequest>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly RequestValidator _validator;

        public Handler(ApplicationDbContext dbContext, RequestValidator validator)
        {
            _dbContext = dbContext;
            _validator = validator;
        }

        public async Task HandleAsync(DeleteTransformRequest request, CancellationToken cancellationToken = default)
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var entity = await _dbContext.Transforms.FindByUidAsync(request.Uid, cancellationToken)
                         ?? throw ApiException.NotFound();

            _dbContext.Transforms.Remove(entity);
            await _dbContext.SaveChangesAsync(CancellationToken.None);
        }
    }

    public sealed class RequestValidator : AbstractValidator<DeleteTransformRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
        }
    }
}
