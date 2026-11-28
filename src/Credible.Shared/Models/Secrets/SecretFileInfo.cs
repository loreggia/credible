namespace Credible.Shared.Models.Secrets;

/// <summary>
/// The file of a file secret, for its default value or an environment, without its content.
/// </summary>
/// <param name="FileName">The file's name, e.g. <c>signing-cert.pfx</c>.</param>
/// <param name="ContentType">The file's media type.</param>
/// <param name="Size">The file's size in bytes.</param>
public sealed record SecretFileInfo(string FileName, string ContentType, long Size);

/// <summary>
/// The names of the multipart parts that upload the files of a file secret.
/// </summary>
public static class SecretFileParts
{
    /// <summary>
    /// The part with the default file.
    /// </summary>
    public const string Default = "default";

    /// <summary>
    /// The name of the part with the file for an environment: the environment's uid.
    /// </summary>
    /// <param name="environmentUid">The environment.</param>
    public static string ForEnvironment(Guid environmentUid) => environmentUid.ToString("D");
}
