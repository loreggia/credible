using System.Linq.Expressions;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Roles;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Roles;

public static class UpdateRole
{
    public sealed class Handler : ICommandHandler<UpdateRoleRequest>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IPermissionService _permissionService;
        private readonly RoleManager<RoleEntity> _roleManager;
        private readonly RequestValidator _validator;

        public Handler(
            ApplicationDbContext dbContext,
            IPermissionService permissionService,
            RoleManager<RoleEntity> roleManager,
            RequestValidator validator
        )
        {
            _dbContext = dbContext;
            _permissionService = permissionService;
            _roleManager = roleManager;
            _validator = validator;
        }

        public async Task HandleAsync(UpdateRoleRequest request, CancellationToken cancellationToken = default)
        {
            RequireAdmin(_permissionService);

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var role = await _dbContext
                .Roles.Include(r => r.Permissions)
                .FirstOrDefaultAsync(r => r.Uid == request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            if (role.Name == SharedGlobals.Roles.Admin)
            {
                throw ApiException.BadRequest("The built-in Admin role can't be changed.");
            }

            role.Name = request.Name;
            role.Description = request.Description;
            SetPermissions(role, request.Permissions);

            var result = await _roleManager.UpdateAsync(role);
            if (!result.Succeeded)
            {
                throw ApiException.BadRequest(
                    "Failed to update the role.",
                    result.Errors.Select(e => e.Description).ToArray()
                );
            }
        }
    }

    public sealed class RequestValidator : AbstractValidator<UpdateRoleRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
            AddRules(this, x => x.Name, x => x.Description, x => x.Permissions);
        }
    }

    /// <summary>
    /// Adds the rules shared by creating and updating a role.
    /// </summary>
    /// <typeparam name="T">The request type.</typeparam>
    /// <param name="validator">The validator to add the rules to.</param>
    /// <param name="name">Selects the role name.</param>
    /// <param name="description">Selects the description.</param>
    /// <param name="permissions">Selects the levels per area.</param>
    internal static void AddRules<T>(
        AbstractValidator<T> validator,
        Expression<Func<T, string>> name,
        Expression<Func<T, string?>> description,
        Expression<Func<T, IEnumerable<AreaPermission>?>> permissions
    )
    {
        validator
            .RuleFor(name)
            .NotEmpty()
            .MaximumLength(256)
            .Must(n => !string.Equals(n, SharedGlobals.Roles.Admin, StringComparison.OrdinalIgnoreCase))
            .WithMessage("This name is reserved.");
        validator.RuleFor(description).MaximumLength(1000);
        validator
            .RuleForEach(permissions)
            .ChildRules(p =>
            {
                p.RuleFor(x => x.Area).IsInEnum();
                p.RuleFor(x => x.Level).IsInEnum();
                p.RuleFor(x => x)
                    .Must(x => PermissionAreaLevels.IsValid(x.Area, x.Level))
                    .WithMessage(x => $"{x.Area} can't be granted {x.Level}.");
            });
        validator
            .RuleFor(permissions)
            .Must(p => p == null || p.Select(x => x.Area).Distinct().Count() == p.Count())
            .WithMessage("Each area can only be listed once.");
    }

    internal static void RequireAdmin(IPermissionService permissionService)
    {
        if (!permissionService.IsAdmin)
        {
            throw ApiException.Forbidden("Only administrators can manage roles.");
        }
    }

    /// <summary>
    /// Sets the levels of a role, keeping only areas above None.
    /// </summary>
    /// <param name="role">The role, with its permissions loaded.</param>
    /// <param name="permissions">The levels per area; missing areas are denied.</param>
    internal static void SetPermissions(RoleEntity role, IEnumerable<AreaPermission>? permissions)
    {
        var wanted = (permissions ?? [])
            .Where(p => p.Level > PermissionLevel.None)
            .ToDictionary(p => p.Area, p => p.Level);

        role.Permissions.RemoveAll(p => !wanted.ContainsKey(p.Area));

        foreach (var (area, level) in wanted)
        {
            var existing = role.Permissions.FirstOrDefault(p => p.Area == area);
            if (existing != null)
            {
                existing.Level = level;
            }
            else
            {
                role.Permissions.Add(new RolePermissionEntity { Area = area, Level = level });
            }
        }
    }
}
