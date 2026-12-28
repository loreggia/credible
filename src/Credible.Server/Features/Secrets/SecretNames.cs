using System.Globalization;
using System.Linq.Expressions;
using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Resources;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Secrets;

/// <summary>
/// The rules for secret names: a secret is read by its path (<c>Apps/Db</c>), so its name can't contain a <c>/</c>,
/// and it's unique in its folder.
/// </summary>
public static class SecretNames
{
    /// <summary>
    /// Adds the rules shared by creating and updating a secret. The name is expected to be trimmed already.
    /// </summary>
    /// <typeparam name="T">The request type.</typeparam>
    /// <param name="validator">The validator to add the rules to.</param>
    /// <param name="name">Selects the secret name.</param>
    internal static void AddRules<T>(AbstractValidator<T> validator, Expression<Func<T, string>> name)
    {
        validator
            .RuleFor(name)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .Must(n => !n.Contains('/'))
            .WithMessage(_ => SecretsTexts.NameInvalid);
    }

    /// <summary>
    /// Throws if another secret in the folder already has <paramref name="name"/>, ignoring case.
    /// </summary>
    /// <param name="dbContext">The database context.</param>
    /// <param name="folderId">The folder.</param>
    /// <param name="name">The name.</param>
    /// <param name="exceptId">The secret that's renamed, which may keep its own name.</param>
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
            await dbContext.Secrets.AnyAsync(
                s => s.FolderId == folderId && s.Name.ToLower() == lower && s.Id != exceptId,
                cancellationToken
            )
        )
        {
            throw ApiException.Conflict(string.Format(CultureInfo.CurrentCulture, SecretsTexts.NameTaken, name));
        }
    }
}
