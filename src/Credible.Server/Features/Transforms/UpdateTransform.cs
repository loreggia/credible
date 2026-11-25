using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Transforms;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Transforms;

public static class UpdateTransform
{
    public sealed class Handler : IRequestHandler<UpdateTransformRequest, UpdateTransformResponse>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly RequestValidator _validator;

        public Handler(ApplicationDbContext dbContext, RequestValidator validator)
        {
            _dbContext = dbContext;
            _validator = validator;
        }

        public async Task<UpdateTransformResponse> HandleAsync(
            UpdateTransformRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var entity = await _dbContext
                .Transforms.Include(t => t.Steps)
                .FindByUidAsync(request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            entity.Name = request.Name;

            // delete removed steps
            entity.Steps.RemoveAll(s => request.Steps.All(rs => rs.Uid != s.Uid));

            // update steps
            foreach (var step in entity.Steps)
            {
                var requestStep = request.Steps.Single(rs => rs.Uid == step.Uid);
                step.Name = requestStep.Name;
                step.Type = requestStep.Type;
                step.Options = Shared.SerializeOptions(requestStep.Options);
            }

            // add new steps
            var toAdd = request.Steps.Where(rs => entity.Steps.All(es => es.Uid != rs.Uid));

            foreach (var newStep in toAdd)
            {
                entity.Steps.Add(
                    new TransformStepEntity
                    {
                        Name = newStep.Name,
                        Type = newStep.Type,
                        Options = Shared.SerializeOptions(newStep.Options),
                    }
                );
            }

            await _dbContext.SaveChangesAsync(CancellationToken.None);

            return new UpdateTransformResponse(entity.Uid, entity.Name);
        }
    }

    public sealed class RequestValidator : AbstractValidator<UpdateTransformRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
            RuleFor(x => x.Name).NotEmpty();
        }
    }
}
