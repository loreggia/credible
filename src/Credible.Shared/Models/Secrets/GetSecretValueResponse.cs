namespace Credible.Shared.Models.Secrets
{
    public record GetSecretValueResponse(Guid Uid, string Name, string? Value);
}
