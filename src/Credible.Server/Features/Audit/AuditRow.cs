using System.Globalization;
using System.Linq.Expressions;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Shared.Models.Secrets;
using Microsoft.EntityFrameworkCore;
using OpenIddict.EntityFrameworkCore.Models;

namespace Credible.Server.Features.Audit;

/// <summary>
/// A row of the database, by its entity and key.
/// </summary>
internal readonly record struct AuditReference(Type Entity, string Key)
{
    public static AuditReference To<TEntity>(long key) =>
        new(typeof(TEntity), key.ToString(CultureInfo.InvariantCulture));

    public static AuditReference To<TEntity>(string key) => new(typeof(TEntity), key);

    public static AuditReference? ToOptional<TEntity>(long? key) => key is { } value ? To<TEntity>(value) : null;
}

/// <summary>
/// What names a row that still exists.
/// </summary>
/// <param name="Reference">The row.</param>
/// <param name="Name">Its own name, or <c>null</c> if it goes by its owner's, e.g. a secret's value.</param>
internal sealed record AuditRow(AuditReference Reference, string? Name)
{
    public Guid? Uid { get; init; }

    /// <summary>
    /// The row it belongs to, e.g. a secret's folder.
    /// </summary>
    public AuditReference? Owner { get; init; }

    /// <summary>
    /// The environment of a secret's value.
    /// </summary>
    public AuditReference? Environment { get; init; }

    /// <summary>
    /// The UID of the user, group or client a permission is granted to.
    /// </summary>
    public Guid? Grantee { get; init; }

    public SecretKind? SecretKind { get; init; }
}

/// <summary>
/// How the rows of an entity are named and found. Folders have none: they come from the folder tree.
/// </summary>
/// <param name="NameProperty">The property that names a deleted row, from its recorded values.</param>
/// <param name="Owner">The entity its rows belong to.</param>
internal abstract record AuditRowSource(string? NameProperty, Type? Owner)
{
    public static readonly IReadOnlyDictionary<Type, AuditRowSource> All = new AuditRowSource[]
    {
        new AuditRowSource<SecretEntity>(nameof(SecretEntity.Name), typeof(FolderEntity), s => new AuditRow(
            AuditReference.To<SecretEntity>(s.Id),
            s.Name
        )
        {
            Uid = s.Uid,
            Owner = AuditReference.To<FolderEntity>(s.FolderId),
            SecretKind = s.Kind,
        }),
        new AuditRowSource<SecretValueEntity>(null, typeof(SecretEntity), v => new AuditRow(
            AuditReference.To<SecretValueEntity>(v.Id),
            null
        )
        {
            Uid = v.Uid,
            Owner = AuditReference.To<SecretEntity>(v.SecretId),
            Environment = AuditReference.ToOptional<EnvironmentEntity>(v.EnvironmentId),
        }),
        new AuditRowSource<SecretValueVersionEntity>(null, typeof(SecretEntity), v => new AuditRow(
            AuditReference.To<SecretValueVersionEntity>(v.Id),
            null
        )
        {
            Uid = v.Uid,
            Owner = AuditReference.To<SecretEntity>(v.SecretId),
            Environment = AuditReference.ToOptional<EnvironmentEntity>(v.EnvironmentId),
        }),
        new AuditRowSource<TransformEntity>(nameof(TransformEntity.Name), typeof(FolderEntity), t => new AuditRow(
            AuditReference.To<TransformEntity>(t.Id),
            t.Name
        )
        {
            Uid = t.Uid,
            Owner = AuditReference.To<FolderEntity>(t.FolderId),
        }),
        new AuditRowSource<TransformStepEntity>(
            nameof(TransformStepEntity.Name),
            typeof(TransformEntity),
            s => new AuditRow(AuditReference.To<TransformStepEntity>(s.Id), s.Name)
            {
                Uid = s.Uid,
                Owner = AuditReference.To<TransformEntity>(s.TransformId),
            }
        ),
        new AuditRowSource<PermissionEntity>(null, typeof(FolderEntity), p => new AuditRow(
            AuditReference.To<PermissionEntity>(p.Id),
            null
        )
        {
            Uid = p.Uid,
            Owner = AuditReference.To<FolderEntity>(p.FolderId),
            Grantee = p.ObjectUid,
        }),
        new AuditRowSource<EnvironmentEntity>(nameof(EnvironmentEntity.Name), null, e => new AuditRow(
            AuditReference.To<EnvironmentEntity>(e.Id),
            e.Name
        )
        {
            Uid = e.Uid,
        }),
        new AuditRowSource<UserEntity>(nameof(UserEntity.Email), null, u => new AuditRow(
            AuditReference.To<UserEntity>(u.Id),
            u.Email
        )
        {
            Uid = u.Uid,
        }),
        new AuditRowSource<UserGroupEntity>(nameof(UserGroupEntity.Name), null, g => new AuditRow(
            AuditReference.To<UserGroupEntity>(g.Id),
            g.Name
        )
        {
            Uid = g.Uid,
        }),
        new AuditRowSource<RoleEntity>(nameof(RoleEntity.Name), null, r => new AuditRow(
            AuditReference.To<RoleEntity>(r.Id),
            r.Name
        )
        {
            Uid = r.Uid,
        }),
        new AuditRowSource<RolePermissionEntity>(null, typeof(RoleEntity), p => new AuditRow(
            AuditReference.To<RolePermissionEntity>(p.Id),
            null
        )
        {
            Owner = AuditReference.To<RoleEntity>(p.RoleId),
        }),
        new AuditRowSource<SettingEntity>(nameof(SettingEntity.Key), null, s => new AuditRow(
            AuditReference.To<SettingEntity>(s.Id),
            s.Key
        )
        {
            Uid = s.Uid,
        }),
        new AuditRowSource<OpenIddictEntityFrameworkCoreApplication>(
            nameof(OpenIddictEntityFrameworkCoreApplication.DisplayName),
            null,
            a => new AuditRow(AuditReference.To<OpenIddictEntityFrameworkCoreApplication>(a.Id!), a.DisplayName)
        ),
        new AuditRowSource<FederatedCredentialEntity>(
            nameof(FederatedCredentialEntity.Name),
            typeof(OpenIddictEntityFrameworkCoreApplication),
            c => new AuditRow(AuditReference.To<FederatedCredentialEntity>(c.Id), c.Name)
            {
                Uid = c.Uid,
                Owner = AuditReference.To<OpenIddictEntityFrameworkCoreApplication>(c.ApplicationId),
            }
        ),
    }.ToDictionary(s => s.Entity);

    public abstract Type Entity { get; }

    public abstract Task<List<AuditRow>> FindByKeyAsync(
        ApplicationDbContext dbContext,
        IReadOnlyCollection<string> keys,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Finds rows by their UID; none if the entity doesn't have one.
    /// </summary>
    public abstract Task<List<AuditRow>> FindByUidAsync(
        ApplicationDbContext dbContext,
        IReadOnlyCollection<Guid> uids,
        CancellationToken cancellationToken
    );
}

/// <inheritdoc cref="AuditRowSource"/>
/// <param name="NameProperty">The property that names a deleted row, from its recorded values.</param>
/// <param name="Owner">The entity its rows belong to.</param>
/// <param name="ToRow">Reads only the columns it needs: a secret's value can hold a large file.</param>
internal sealed record AuditRowSource<TEntity>(
    string? NameProperty,
    Type? Owner,
    Expression<Func<TEntity, AuditRow>> ToRow
) : AuditRowSource(NameProperty, Owner)
    where TEntity : class
{
    public override Type Entity => typeof(TEntity);

    public override Task<List<AuditRow>> FindByKeyAsync(
        ApplicationDbContext dbContext,
        IReadOnlyCollection<string> keys,
        CancellationToken cancellationToken
    )
    {
        var key = dbContext.Model.FindEntityType(typeof(TEntity))!.FindPrimaryKey()!.Properties.Single();
        var keyName = key.Name;
        IQueryable<TEntity> rows = dbContext.Set<TEntity>();
        if (key.ClrType == typeof(string))
        {
            rows = rows.Where(e => keys.Contains(EF.Property<string>(e, keyName)));
        }
        else
        {
            var ids = keys.Select(k => long.TryParse(k, out var id) ? id : (long?)null).OfType<long>().ToList();
            rows = rows.Where(e => ids.Contains(EF.Property<long>(e, keyName)));
        }

        return rows.Select(ToRow).ToListAsync(cancellationToken);
    }

    public override async Task<List<AuditRow>> FindByUidAsync(
        ApplicationDbContext dbContext,
        IReadOnlyCollection<Guid> uids,
        CancellationToken cancellationToken
    ) =>
        dbContext.Model.FindEntityType(typeof(TEntity))!.FindProperty(nameof(IEntity.Uid)) == null
            ? []
            : await dbContext
                .Set<TEntity>()
                .Where(e => uids.Contains(EF.Property<Guid>(e, nameof(IEntity.Uid))))
                .Select(ToRow)
                .ToListAsync(cancellationToken);
}
