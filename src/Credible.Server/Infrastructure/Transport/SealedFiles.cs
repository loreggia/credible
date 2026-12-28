using System.Globalization;
using System.Security.Cryptography;
using Credible.Server.Resources;
using Credible.Shared.Transport;

namespace Credible.Server.Infrastructure.Transport;

/// <summary>
/// Seals the files that go to the clients and opens the ones they upload, with a transport session: a sealed file is
/// <see cref="TransportProtocol.SealedContentType"/>, with its own content type packed inside
/// (<see cref="TransportProtocol.PackFile"/>).
/// </summary>
public static class SealedFiles
{
    /// <summary>
    /// Seals a file for a response.
    /// </summary>
    /// <param name="key">The session key.</param>
    /// <param name="contentType">The file's content type.</param>
    /// <param name="content">The file.</param>
    /// <returns>The sealed file.</returns>
    public static byte[] Seal(byte[] key, string contentType, byte[] content) =>
        TransportCrypto.Seal(key, TransportProtocol.PackFile(contentType, content), TransportDirection.Response);

    /// <summary>
    /// Opens the sealed files of a request: with a session every file must be sealed, without one none may be.
    /// </summary>
    /// <param name="files">The uploaded files.</param>
    /// <param name="key">The session key, or null without a session.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The files, opened.</returns>
    /// <exception cref="ApiException">Bad request: a file is sealed without a session, plain with one, or can't be
    /// opened.</exception>
    public static async Task<IFormFileCollection> OpenAsync(
        IFormFileCollection files,
        byte[]? key,
        CancellationToken cancellationToken = default
    )
    {
        if (key == null)
        {
            return files.Any(f => f.ContentType == TransportProtocol.SealedContentType)
                ? throw ApiException.BadRequest(ApiTexts.SealedFileNeedsSession)
                : files;
        }

        var opened = new FormFileCollection();
        foreach (var file in files)
        {
            if (file.ContentType != TransportProtocol.SealedContentType)
            {
                throw ApiException.BadRequest(
                    string.Format(CultureInfo.CurrentCulture, ApiTexts.FileNotSealed, file.FileName)
                );
            }

            await using var stream = new MemoryStream();
            await file.CopyToAsync(stream, cancellationToken);
            string contentType;
            byte[] content;
            try
            {
                (contentType, content) = TransportProtocol.UnpackFile(
                    TransportCrypto.Open(key, stream.ToArray(), TransportDirection.Request)
                );
            }
            catch (Exception ex) when (ex is CryptographicException or FormatException)
            {
                throw ApiException.BadRequest(
                    string.Format(CultureInfo.CurrentCulture, ApiTexts.FileSealInvalid, file.FileName)
                );
            }

            opened.Add(
                new FormFile(new MemoryStream(content), 0, content.Length, file.Name, file.FileName)
                {
                    Headers = new HeaderDictionary(),
                    ContentType = contentType,
                }
            );
        }

        return opened;
    }
}
