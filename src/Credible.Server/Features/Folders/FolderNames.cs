using System.Globalization;
using System.Linq.Expressions;
using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Resources;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Folders;

/// <summary>
/// The rules for folder names: folders are addressed by their path (<c>Apps/Db</c>), so a name can't contain a
/// <c>/</c> (or a <c>\</c>, typed for one on Windows), and it's unique among the folder's siblings.
/// </summary>
public static class FolderNames
{
    private static readonly char[] Separators = ['/', '\\'];

    /// <summary>
    /// Adds the rules shared by creating and updating a folder. The name is expected to be trimmed already.
    /// </summary>
    /// <typeparam name="T">The request type.</typeparam>
    /// <param name="validator">The validator to add the rules to.</param>
    /// <param name="name">Selects the folder name.</param>
    internal static void AddRules<T>(AbstractValidator<T> validator, Expression<Func<T, string>> name)
    {
        validator
            .RuleFor(name)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .MaximumLength(255)
            .Must(n => n.IndexOfAny(Separators) < 0)
            .WithMessage(_ => FoldersTexts.NameInvalid);
    }

    /// <summary>
    /// Throws if another folder under the same parent (or another root folder) already has <paramref name="name"/>,
    /// ignoring case.
    /// </summary>
    /// <param name="dbContext">The database context.</param>
    /// <param name="parentId">The parent folder, or null for a root folder.</param>
    /// <param name="name">The name.</param>
    /// <param name="exceptId">The folder that's renamed or moved, which may keep its own name.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    internal static async Task EnsureNameIsFreeAsync(
        ApplicationDbContext dbContext,
        long? parentId,
        string name,
        long? exceptId,
        CancellationToken cancellationToken
    )
    {
        var lower = name.ToLowerInvariant();
        if (
            await dbContext.Folders.AnyAsync(
                f => f.ParentId == parentId && f.Name.ToLower() == lower && f.Id != exceptId,
                cancellationToken
            )
        )
        {
            throw ApiException.Conflict(string.Format(CultureInfo.CurrentCulture, FoldersTexts.NameTaken, name));
        }
    }
}
