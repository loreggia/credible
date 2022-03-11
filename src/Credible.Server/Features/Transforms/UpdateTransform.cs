using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Transforms;
using FluentValidation;
using MediatR;

namespace Credible.Server.Features.Transforms;

public static class UpdateTransform
{
    public sealed class Handler : IRequestHandler<UpdateTransformRequest, UpdateTransformResponse>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<UpdateTransformResponse> Handle(UpdateTransformRequest request, CancellationToken cancellationToken)
        {
            var entity = await _dbContext.Transforms.FindByUidAsync(request.Uid, cancellationToken)
                         ?? throw ApiException.NotFound();

            entity.Name = request.Name;

            await _dbContext.SaveChangesAsync(CancellationToken.None);

            return new UpdateTransformResponse(entity.Uid, entity.Name);
        }
    }

    public sealed class Validator : AbstractValidator<UpdateTransformRequest>
    {
        public Validator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
            RuleFor(x => x.Name).NotEmpty();
        }
    }
}
