using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Options;

namespace Credible.Server.Authentication;

/// <summary>
/// Loads the certificates configured in <see cref="CertificateOptions"/>.
/// </summary>
public static class CertificateLoader
{
    /// <summary>
    /// The flags for loading a certificate's private key: it isn't persisted anywhere (macOS doesn't support ephemeral
    /// keys).
    /// </summary>
    public static X509KeyStorageFlags KeyStorageFlags =>
        OperatingSystem.IsMacOS() ? X509KeyStorageFlags.DefaultKeySet : X509KeyStorageFlags.EphemeralKeySet;

    /// <summary>
    /// Loads the certificate configured in <paramref name="options"/>.
    /// </summary>
    /// <param name="options">The configured certificate.</param>
    /// <param name="name">The name of the setting, e.g. <c>Credible:Authentication:SigningCertificate</c>, for errors.</param>
    /// <returns>The certificate, with its private key.</returns>
    /// <exception cref="OptionsValidationException">
    /// The certificate is configured both ways, can't be loaded or has no private key.
    /// </exception>
    public static X509Certificate2 Load(CertificateOptions options, string name)
    {
        var hasPath = !string.IsNullOrWhiteSpace(options.Path);
        var hasThumbprint = !string.IsNullOrWhiteSpace(options.Thumbprint);

        if (hasPath == hasThumbprint)
        {
            throw Invalid(name, hasPath ? "Set either Path or Thumbprint, not both." : "Set Path or Thumbprint.");
        }

        var certificate = hasPath ? LoadFromFile(options.Path!, options.Password, name) : LoadFromStore(options, name);

        if (!certificate.HasPrivateKey)
        {
            certificate.Dispose();
            throw Invalid(name, "The certificate has no private key.");
        }

        return certificate;
    }

    private static X509Certificate2 LoadFromFile(string path, string? password, string name)
    {
        if (!File.Exists(path))
        {
            throw Invalid(name, $"The file '{path}' doesn't exist.");
        }

        try
        {
            return X509CertificateLoader.LoadPkcs12FromFile(path, password, KeyStorageFlags);
        }
        catch (CryptographicException ex)
        {
            throw Invalid(name, $"The file '{path}' can't be loaded, check the password: {ex.Message}");
        }
    }

    private static X509Certificate2 LoadFromStore(CertificateOptions options, string name)
    {
        // thumbprints copied from the Windows certificate dialog can contain spaces and an invisible mark
        var thumbprint = new string(options.Thumbprint!.Where(char.IsAsciiHexDigit).ToArray());

        using var store = new X509Store(StoreName.My, options.StoreLocation);
        try
        {
            store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
        }
        catch (CryptographicException ex)
        {
            throw Invalid(name, $"The {options.StoreLocation} certificate store can't be opened: {ex.Message}");
        }

        var certificates = store.Certificates.Find(X509FindType.FindByThumbprint, thumbprint, validOnly: false);
        try
        {
            if (certificates.Count == 0)
            {
                throw Invalid(
                    name,
                    $"No certificate with the thumbprint '{thumbprint}' in the {options.StoreLocation} store."
                );
            }

            // keep the found certificate, dispose the rest
            var certificate = certificates[0];
            certificates.RemoveAt(0);
            return certificate;
        }
        finally
        {
            foreach (var certificate in certificates)
            {
                certificate.Dispose();
            }
        }
    }

    private static OptionsValidationException Invalid(string name, string message) =>
        new(name, typeof(CertificateOptions), [$"{name}: {message}"]);
}
