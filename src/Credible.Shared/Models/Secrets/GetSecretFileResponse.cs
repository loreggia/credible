namespace Credible.Shared.Models.Secrets
{
    public record GetSecretFileResponse(string Name, string ContentType, Stream Stream);
}
