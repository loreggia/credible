using System.Globalization;
using Credible.Server.Extensions;
using Credible.Server.Infrastructure;
using Credible.Server.Models;
using Credible.Server.Resources;
using Credible.Shared.Models.Permissions;

namespace Credible.Server.Services;

/// <summary>
/// What the current principal may do in a folder, for the folder itself and its default values, and for each
/// environment's overrides. A folder permission can be limited to environments: it grants its level for those, and
/// at most Read on the folder.
/// </summary>
public sealed class FolderAccess
{
    private readonly Folder? _folder;
    private readonly bool _isAdmin;
    private readonly bool _isClient;
    private readonly Guid? _userUid;

    internal FolderAccess(Folder? folder, Guid? userUid, bool isAdmin, bool isClient)
    {
        _folder = folder;
        _userUid = userUid;
        _isAdmin = isAdmin;
        _isClient = isClient;
        Level = For(null);
    }

    /// <summary>
    /// The level on the folder itself: its items, settings and default values.
    /// </summary>
    public PermissionLevel Level { get; }

    /// <summary>
    /// Gets the level for an environment's values.
    /// </summary>
    /// <param name="environmentUid">The environment, or null for the folder and its default values.</param>
    public PermissionLevel For(Guid? environmentUid)
    {
        if (_isAdmin)
        {
            return PermissionLevel.Write;
        }

        return _folder == null || _userUid == null
            ? PermissionLevel.None
            : _folder.GetPermission(_userUid.Value, environmentUid);
    }

    /// <summary>
    /// Whether the values of an environment can be read.
    /// </summary>
    /// <param name="environmentUid">The environment, or null for the default values.</param>
    public bool CanRead(Guid? environmentUid) => For(environmentUid) >= PermissionLevel.Read;

    /// <summary>
    /// Throws a forbidden <see cref="ApiException"/> unless the folder, or an environment's values, can be accessed
    /// with <paramref name="level"/>.
    /// </summary>
    /// <param name="level">The level that's needed.</param>
    /// <param name="environmentUid">The environment, or null for the folder and its default values.</param>
    /// <param name="environmentName">The environment's name, for the message.</param>
    public void Require(PermissionLevel level, Guid? environmentUid = null, string? environmentName = null)
    {
        if (For(environmentUid) >= level)
        {
            return;
        }

        if (environmentUid == null)
        {
            throw ApiException.Forbidden(
                string.Format(CultureInfo.CurrentCulture, PermissionsTexts.NeedsFolder, level.GetDisplayName())
            );
        }

        var message = (_isClient, level) switch
        {
            (true, PermissionLevel.Write) => PermissionsTexts.ClientCantChange,
            (true, _) => PermissionsTexts.ClientCantRead,
            (false, PermissionLevel.Write) => PermissionsTexts.YouCantChange,
            _ => PermissionsTexts.YouCantRead,
        };
        throw ApiException.Forbidden(string.Format(CultureInfo.CurrentCulture, message, environmentName));
    }
}
