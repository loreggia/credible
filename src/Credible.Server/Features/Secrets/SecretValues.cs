using System.Linq.Expressions;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Secrets;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Secrets;

/// <summary>
/// Sets the default value and the per-environment overrides of a secret, for creating and updating it.
/// </summary>
internal static class SecretValues
{
    /// <summary>
    /// Adds the rules for the overrides of a create or update request.
    /// </summary>
    /// <typeparam name="T">The request type.</typeparam>
    /// <param name="validator">The validator to add the rules to.</param>
    /// <param name="overrides">Selects the overrides.</param>
    public static void AddRules<T>(
        AbstractValidator<T> validator,
        Expression<Func<T, IEnumerable<SecretValueOverride>?>> overrides
    )
    {
        validator
            .RuleForEach(overrides)
            .ChildRules(o =>
            {
                o.RuleFor(x => x.EnvironmentUid).NotEqual(Guid.Empty);
                o.RuleFor(x => x.Value).NotNull().WithMessage("An override needs a value; remove it instead.");
            });
        validator
            .RuleFor(overrides)
            .Must(o => o == null || o.Select(x => x.EnvironmentUid).Distinct().Count() == o.Count())
            .WithMessage("Each environment can only be overridden once.");
    }

    /// <summary>
    /// Sets the default value: adds, changes or removes (for null) the value without an environment.
    /// </summary>
    /// <param name="secret">The secret, with its values loaded.</param>
    /// <param name="value">The default value, or null for none.</param>
    public static void SetDefault(SecretEntity secret, string? value) => Set(secret, null, value);

    /// <summary>
    /// Sets the overrides to exactly <paramref name="overrides"/>: other environments lose theirs.
    /// </summary>
    /// <param name="dbContext">The database context.</param>
    /// <param name="secret">The secret, with its values loaded.</param>
    /// <param name="overrides">The overrides.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <exception cref="ApiException">Bad request: an environment doesn't exist.</exception>
    public static async Task SetOverridesAsync(
        ApplicationDbContext dbContext,
        SecretEntity secret,
        IEnumerable<SecretValueOverride> overrides,
        CancellationToken cancellationToken
    )
    {
        var wanted = overrides.ToList();
        var uids = wanted.Select(o => o.EnvironmentUid).ToList();
        var environments = await dbContext
            .Environments.Where(e => uids.Contains(e.Uid))
            .ToDictionaryAsync(e => e.Uid, cancellationToken);

        if (environments.Count != uids.Count)
        {
            throw ApiException.BadRequest("Unknown environment.");
        }

        var wantedIds = wanted.Select(o => environments[o.EnvironmentUid].Id).ToHashSet();
        secret.Values.RemoveAll(v => v.EnvironmentId is { } id && !wantedIds.Contains(id));

        foreach (var o in wanted)
        {
            Set(secret, environments[o.EnvironmentUid], o.Value);
        }
    }

    private static void Set(SecretEntity secret, EnvironmentEntity? environment, string? value)
    {
        var environmentId = environment?.Id;
        var existing = secret.Values.FirstOrDefault(v => v.EnvironmentId == environmentId);

        if (value == null)
        {
            if (existing != null)
            {
                secret.Values.Remove(existing);
            }
        }
        else if (existing == null)
        {
            secret.Values.Add(
                new SecretValueEntity
                {
                    Environment = environment,
                    EnvironmentId = environmentId,
                    Value = value,
                }
            );
        }
        else if (existing.Value != value)
        {
            existing.Value = value;
        }
    }
}
