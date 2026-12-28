using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Server.Resources;
using Credible.Server.Services;
using Credible.Shared.Models.Roles;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace Credible.Server.Features.Roles;

public static class CreateRole
{
    public sealed class Handler : IRequestHandler<CreateRoleRequest, CreateRoleResponse>
    {
        private readonly IPermissionService _permissionService;
        private readonly RoleManager<RoleEntity> _roleManager;
        private readonly RequestValidator _validator;

        public Handler(
            IPermissionService permissionService,
            RoleManager<RoleEntity> roleManager,
            RequestValidator validator
        )
        {
            _permissionService = permissionService;
            _roleManager = roleManager;
            _validator = validator;
        }

        public async Task<CreateRoleResponse> HandleAsync(
            CreateRoleRequest request,
            CancellationToken cancellationToken = default
        )
        {
            UpdateRole.RequireAdmin(_permissionService);

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var role = new RoleEntity { Name = request.Name, Description = request.Description };
            UpdateRole.SetPermissions(role, request.Permissions);

            var result = await _roleManager.CreateAsync(role);
            if (!result.Succeeded)
            {
                throw ApiException.BadRequest(
                    RolesTexts.CreateFailed,
                    result.Errors.Select(e => e.Description).ToArray()
                );
            }

            return new CreateRoleResponse(role.Uid, role.Name);
        }
    }

    public sealed class RequestValidator : AbstractValidator<CreateRoleRequest>
    {
        public RequestValidator()
        {
            UpdateRole.AddRules(this, x => x.Name, x => x.Description, x => x.Permissions);
        }
    }
}
