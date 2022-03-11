using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Transforms;
using FluentValidation;
using MediatR;

namespace Credible.Server.Features.Transforms;

public static class DeleteTransform
{
    public sealed class Handler : IRequestHandler<DeleteTransformRequest>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<Unit> Handle(DeleteTransformRequest request, CancellationToken cancellationToken)
        {
            var entity = await _dbContext.Transforms.FindByUidAsync(request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            _dbContext.Transforms.Remove(entity);
            await _dbContext.SaveChangesAsync(CancellationToken.None);

            return Unit.Value;
        }
    }

    public sealed class Validator : AbstractValidator<DeleteTransformRequest>
    {
        public Validator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
        }
    }
}
