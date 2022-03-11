using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Shared.Models.Transforms;
using FluentValidation;
using MediatR;

namespace Credible.Server.Features.Transforms;

public static class CreateTransform
{
    public sealed class Handler : IRequestHandler<CreateTransformRequest, CreateTransformResponse>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<CreateTransformResponse> Handle(CreateTransformRequest request, CancellationToken cancellationToken)
        {
            var entity = new TransformEntity
            {
                Name = request.Name
            };

            await _dbContext.Transforms.AddAsync(entity, cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);

            return new CreateTransformResponse(entity.Uid, entity.Name);
        }
    }

    public sealed class Validator : AbstractValidator<CreateTransformRequest>
    {
        public Validator()
        {
            RuleFor(x => x.Name).NotEmpty();
        }
    }
}
