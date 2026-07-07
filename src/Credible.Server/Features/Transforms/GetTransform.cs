using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Transforms;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Transforms;

public static class GetTransform
{
    public sealed class Handler : IRequestHandler<GetTransformRequest, GetTransformResponse>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<GetTransformResponse> Handle(GetTransformRequest request, CancellationToken cancellationToken)
        {
            var data = await _dbContext
                .Transforms
                .Where(t => t.Uid == request.Uid)
                .Select(t => new
                {
                    t.Uid,
                    t.Name,
                    Steps = t.Steps.Select(s => new
                    {
                        s.Uid,
                        s.Type,
                        s.Name,
                        s.Options
                    })
                })
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw ApiException.NotFound();

            return new GetTransformResponse(data.Uid, data.Name, data.Steps.Select(step => new GetTransformResponse.TransformStep(step.Uid, step.Type, step.Name, Shared.DeserializeOptions(step.Options))).ToList());
        }
    }

    public sealed class Validator : AbstractValidator<GetTransformRequest>
    {
        public Validator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
        }
    }
}
