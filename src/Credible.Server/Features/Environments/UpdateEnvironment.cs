using System.Globalization;
using System.Linq.Expressions;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Server.Resources;
using Credible.Server.Services;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Permissions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Environments;

public static class UpdateEnvironment
{
    public sealed class Handler : ICommandHandler<UpdateEnvironmentRequest>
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

        public async Task HandleAsync(UpdateEnvironmentRequest request, CancellationToken cancellationToken = default)
        {
            await _permissionService.RequireAreaPermissionAsync(
                PermissionArea.Environments,
                PermissionLevel.Write,
                cancellationToken
            );

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var entity = await _dbContext.Environments.FindByUidAsync(request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            await EnsureNameIsFreeAsync(_dbContext, request.Name, entity.Id, cancellationToken);

            entity.Name = request.Name;
            entity.NormalizedName = EnvironmentEntity.Normalize(request.Name);
            entity.Description = request.Description;

            await _dbContext.SaveChangesAsync(CancellationToken.None);
        }
    }

    public sealed class RequestValidator : AbstractValidator<UpdateEnvironmentRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
            AddRules(this, x => x.Name, x => x.Description);
        }
    }

    /// <summary>
    /// Adds the rules shared by creating and updating an environment.
    /// </summary>
    /// <typeparam name="T">The request type.</typeparam>
    /// <param name="validator">The validator to add the rules to.</param>
    /// <param name="name">Selects the environment name.</param>
    /// <param name="description">Selects the description.</param>
    internal static void AddRules<T>(
        AbstractValidator<T> validator,
        Expression<Func<T, string>> name,
        Expression<Func<T, string?>> description
    )
    {
        validator.RuleFor(name).NotEmpty().Must(EnvironmentNames.IsValid).WithMessage(_ => EnvironmentNames.Rule);
        validator.RuleFor(description).MaximumLength(1000);
    }

    /// <summary>
    /// Throws if another environment already has <paramref name="name"/>, ignoring case.
    /// </summary>
    /// <param name="dbContext">The database context.</param>
    /// <param name="name">The name.</param>
    /// <param name="exceptId">The environment that's renamed, which may keep its own name.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    internal static async Task EnsureNameIsFreeAsync(
        ApplicationDbContext dbContext,
        string name,
        long? exceptId,
        CancellationToken cancellationToken
    )
    {
        var normalized = EnvironmentEntity.Normalize(name);
        if (
            await dbContext.Environments.AnyAsync(
                e => e.NormalizedName == normalized && e.Id != exceptId,
                cancellationToken
            )
        )
        {
            throw ApiException.BadRequest(string.Format(CultureInfo.CurrentCulture, EnvironmentsTexts.NameTaken, name));
        }
    }
}
