using System.Globalization;
using System.Linq.Expressions;
using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Resources;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Transforms;

/// <summary>
/// The rules for transform names: a transform is run by its path, so its name can't contain a <c>/</c>, and it's
/// unique in its folder.
/// </summary>
public static class TransformNames
{
    /// <summary>
    /// Adds the rules shared by creating and updating a transform.
    /// </summary>
    /// <typeparam name="T">The request type.</typeparam>
    /// <param name="validator">The validator to add the rules to.</param>
    /// <param name="name">Selects the transform name.</param>
    internal static void AddRules<T>(AbstractValidator<T> validator, Expression<Func<T, string>> name)
    {
        validator
            .RuleFor(name)
            .NotEmpty()
            .MaximumLength(255)
            .Must(n => !n.Contains('/'))
            .WithMessage(_ => TransformsTexts.NameInvalid);
    }

    /// <summary>
    /// Throws if another transform in the folder already has <paramref name="name"/>, ignoring case.
    /// </summary>
    /// <param name="dbContext">The database context.</param>
    /// <param name="folderId">The folder.</param>
    /// <param name="name">The name.</param>
    /// <param name="exceptId">The transform that's renamed, which may keep its own name.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    internal static async Task EnsureNameIsFreeAsync(
        ApplicationDbContext dbContext,
        long folderId,
        string name,
        long? exceptId,
        CancellationToken cancellationToken
    )
    {
        var lower = name.ToLowerInvariant();
        if (
            await dbContext.Transforms.AnyAsync(
                t => t.FolderId == folderId && t.Name.ToLower() == lower && t.Id != exceptId,
                cancellationToken
            )
        )
        {
            throw ApiException.BadRequest(string.Format(CultureInfo.CurrentCulture, TransformsTexts.NameTaken, name));
        }
    }
}
