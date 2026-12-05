namespace Credible.CLI.Manifest;

/// <summary>
/// A <see cref="ProjectManifest"/> and where it was read from.
/// </summary>
/// <param name="Path">The manifest's full path.</param>
/// <param name="Content">The manifest.</param>
public sealed record LoadedManifest(string Path, ProjectManifest Content)
{
    /// <summary>
    /// The directory the manifest's file paths are relative to.
    /// </summary>
    public string Directory => System.IO.Path.GetDirectoryName(Path)!;

    /// <summary>
    /// The full path of a path in the manifest.
    /// </summary>
    public string Resolve(string path) => System.IO.Path.GetFullPath(path, Directory);
}
