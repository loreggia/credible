using System.Text;

namespace Credible.Server.Encryption;

public sealed class SecretProtector : ISecretProtector
{
    private readonly DataKeyRing _keyRing;

    public SecretProtector(DataKeyRing keyRing)
    {
        _keyRing = keyRing;
    }

    public bool IsEnabled => _keyRing.IsConfigured;

    public ProtectedData Protect(ReadOnlySpan<byte> plaintext, string purpose)
    {
        if (!_keyRing.IsConfigured)
        {
            return new ProtectedData(null, plaintext.ToArray());
        }

        // never stores plaintext although a KEK is configured
        var current = _keyRing.Current
            ?? throw new InvalidOperationException(
                "The data keys aren't loaded yet: DataKeyRing.InitializeAsync has to run on startup first."
            );
        return new ProtectedData(
            current.Id,
            AeadEnvelope.Seal(current.Key, plaintext, Encoding.UTF8.GetBytes(purpose))
        );
    }

    public async ValueTask<byte[]> UnprotectAsync(
        long? keyId,
        byte[] data,
        string purpose,
        CancellationToken cancellationToken = default
    )
    {
        if (keyId is not { } id)
        {
            return data;
        }

        var key = await _keyRing.GetAsync(id, cancellationToken);
        return AeadEnvelope.Open(key, data, Encoding.UTF8.GetBytes(purpose));
    }
}
