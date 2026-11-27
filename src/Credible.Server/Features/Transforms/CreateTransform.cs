using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Transforms;
using FluentValidation;

namespace Credible.Server.Features.Transforms;

public static class CreateTransform
{
    public sealed class Handler : IRequestHandler<CreateTransformRequest, CreateTransformResponse>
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

        public async Task<CreateTransformResponse> HandleAsync(
            CreateTransformRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _permissionService.RequireAreaPermissionAsync(
                PermissionArea.Transforms,
                PermissionLevel.Write,
                cancellationToken
            );

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var entity = new TransformEntity { Name = request.Name };
            entity.Steps.AddRange(
                request.Steps.Select(
                    (s, index) =>
                        new TransformStepEntity
                        {
                            Name = s.Name,
                            Type = s.Type,
                            Options = Shared.SerializeOptions(s.Options),
                            Order = index,
                        }
                )
            );

            await _dbContext.Transforms.AddAsync(entity, cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);

            return new CreateTransformResponse(entity.Uid, entity.Name);
        }
    }

    public sealed class RequestValidator : AbstractValidator<CreateTransformRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Name).NotEmpty();
        }
    }
}
