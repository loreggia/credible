using Credible.Shared.Models.Secrets;

namespace Credible.Shared.Models.Folders;

/// <summary>
/// A secret or a transform in a folder's list.
/// </summary>
/// <param name="Uid">The item's uid.</param>
/// <param name="Name">The item's name.</param>
/// <param name="Type">Whether it's a value secret, a file secret or a transform.</param>
/// <param name="ValueSource">Where a secret's value comes from for the environment of the request; None for a
/// transform.</param>
/// <param name="File">The file of a file secret for the environment of the request.</param>
/// <param name="Version">The version of the secret's value for the environment of the request; null for a transform
/// or a secret without a value.</param>
/// <param name="IsRevoked">Whether the secret's value for the environment of the request is revoked.</param>
/// <param name="Expiry">When the secret's value for the environment of the request expires, or null if it
/// doesn't.</param>
/// <param name="OtherExpiry">The soonest expiry of the secret's other values that other environments use (their
/// overrides, and the default when the environment of the request has an override), leaving out revoked ones; null if
/// none of them expires.</param>
public sealed record FolderItem(
    Guid Uid,
    string Name,
    FolderItemType Type,
    SecretValueSource ValueSource = SecretValueSource.None,
    SecretFileInfo? File = null,
    int? Version = null,
    bool IsRevoked = false,
    SecretExpiry? Expiry = null,
    EnvironmentExpiry? OtherExpiry = null
);
