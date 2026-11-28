using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Secrets;

public static class GetSecret
{
    public sealed class Handler : IRequestHandler<GetSecretRequest, GetSecretResponse>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IPermissionService _permissionService;
        private readonly RequestValidator _validator;

        public Handler(ApplicationDbContext dbContext, IPermissionService permissionService, RequestValidator validator)
        {
            _dbContext = dbContext;
            _permissionService = permissionService;
            _validator = validator;
        }

        public async Task<GetSecretResponse> HandleAsync(
            GetSecretRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var secret = await _dbContext
                .Secrets.Select(s => new
                {
                    s.Uid,
                    s.Name,
                    Value = s.Values.Where(v => v.EnvironmentId == null).Select(v => v.Value).FirstOrDefault(),
                    Overrides = s
                        .Values.Where(v => v.Environment != null)
                        .OrderBy(v => v.Environment!.SortOrder)
                        .ThenBy(v => v.Environment!.NormalizedName)
                        .Select(v => new
                        {
                            v.Environment!.Uid,
                            v.Environment.Name,
                            v.Value,
                        })
                        .ToList(),
                    FolderUid = s.Folder.Uid,
                    Files = s.Files.Select(f => new
                    {
                        f.Uid,
                        f.Name,
                        f.ContentType,
                        f.Created,
                    }),
                })
                .SingleOrDefaultAsync(s => s.Uid == request.Uid, cancellationToken)
                ?? throw ApiException.NotFound("The secret does not exist.");

            await _permissionService.RequireFolderPermissionAsync(
                secret.FolderUid,
                PermissionLevel.Read,
                cancellationToken
            );

            return new GetSecretResponse(
                secret.Uid,
                secret.FolderUid,
                secret.Name,
                secret.Value,
                secret.Files.Select(x => new SecretFile(x.Uid, x.Name, x.ContentType, x.Created)).ToList(),
                secret.Overrides.Select(o => new SecretEnvironmentValue(o.Uid, o.Name, o.Value)).ToList()
            );
        }
    }

    public sealed class RequestValidator : AbstractValidator<GetSecretRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
        }
    }
}
