namespace Credible.Server.DataAccess.Entities
{
    public class SecretFileEntity : Entity
    {
        public byte[] Content { get; set; } = null!;
        public string ContentType { get; set; } = null!;
        public string Name { get; set; } = null!;
        public SecretEntity Secret { get; set; } = null!;
    }
}
