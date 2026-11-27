using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Transforms;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Transforms;

public static class GetTransform
{
    public sealed class Handler : IRequestHandler<GetTransformRequest, GetTransformResponse>
    {
        private readonly IPermissionService _permissionService;
        private readonly ApplicationDbContext _dbContext;
        private readonly RequestValidator _validator;

        public Handler(IPermissionService permissionService, ApplicationDbContext dbContext, RequestValidator validator)
        {
            _permissionService = permissionService;
            _dbContext = dbContext;
            _validator = validator;
        }

        public async Task<GetTransformResponse> HandleAsync(
            GetTransformRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _permissionService.RequireAreaPermissionAsync(
                PermissionArea.Transforms,
                PermissionLevel.Read,
                cancellationToken
            );

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var data = await _dbContext
                .Transforms.Where(t => t.Uid == request.Uid)
                .Select(t => new
                {
                    t.Uid,
                    t.Name,
                    Steps = t
                        .Steps.OrderBy(s => s.Order)
                        .ThenBy(s => s.Id)
                        .Select(s => new
                        {
                            s.Uid,
                            s.Type,
                            s.Name,
                            s.Options,
                        }),
                })
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw ApiException.NotFound();

            return new GetTransformResponse(
                data.Uid,
                data.Name,
                data.Steps.Select(step => new GetTransformResponse.TransformStep(
                        step.Uid,
                        step.Type,
                        step.Name,
                        Shared.DeserializeOptions(step.Options)
                    ))
                    .ToList()
            );
        }
    }

    public sealed class RequestValidator : AbstractValidator<GetTransformRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
        }
    }
}
