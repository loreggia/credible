namespace Credible.CLI.Configuration;

/// <summary>
/// The folder that secret and transform paths are relative to, from <c>--scope</c>, <c>Credible:Scope</c>
/// (<c>Credible__Scope</c>), <c>CREDIBLE_SCOPE</c> or the <c>scope</c> of the project's <c>credible.json</c>, in this
/// order. A path that starts with <c>/</c> is absolute; <c>/</c> as the scope turns it off. Without a scope, paths
/// are absolute, as they always were.
/// </summary>
public class ScopeOptions
{
    public const string Key = "Credible:Scope";

    public const string Variable = "CREDIBLE_SCOPE";

    /// <summary>
    /// The scope of the project's <c>credible.json</c>, see <see cref="Manifest.ManifestConfigurationSource"/>.
    /// </summary>
    public const string ManifestKey = "Credible:Manifest:Scope";

    private string? _folder;

    /// <summary>
    /// The scope's folder path without leading and trailing slashes, e.g. <c>MyApp/Backend</c>, or null for none.
    /// </summary>
    public string? Folder
    {
        get => _folder;
        set => _folder = value?.Trim().Trim('/') is { Length: > 0 } folder ? folder : null;
    }

    /// <summary>
    /// The full path of a path as the user wrote it: relative to the scope, or absolute when it starts with
    /// <c>/</c>. The result has no leading or trailing slashes; an empty result is the root.
    /// </summary>
    public string Resolve(string path)
    {
        var trimmed = path.Trim();
        var relative = trimmed.Trim('/');
        if (trimmed.StartsWith('/') || Folder == null)
        {
            return relative;
        }

        return relative.Length == 0 ? Folder : $"{Folder}/{relative}";
    }

    /// <summary>
    /// The transform of a path or a UID: a path is resolved like <see cref="Resolve"/>, a UID is kept.
    /// </summary>
    public string ResolveTransform(string uidOrPath) =>
        Guid.TryParse(uidOrPath, out _) ? uidOrPath : Resolve(uidOrPath);

    /// <summary>
    /// A full path as it's shown to the user, so that <see cref="Resolve"/> gives it back: relative to the scope if
    /// it's inside it, otherwise absolute with a leading <c>/</c>. Without a scope, the path itself.
    /// </summary>
    public string Relativize(string fullPath)
    {
        if (Folder == null)
        {
            return fullPath;
        }

        if (IsInside(fullPath))
        {
            return fullPath[(Folder.Length + 1)..];
        }

        return "/" + fullPath;
    }

    /// <summary>
    /// Whether a full path is below the scope's folder (not the folder itself); always true without a scope.
    /// </summary>
    public bool IsInside(string fullPath) =>
        Folder == null || fullPath.StartsWith(Folder + "/", StringComparison.OrdinalIgnoreCase);
}
