namespace Credible.Shared.Models;

public class Application
{
    public Application(string id, string clientId, string? name)
    {
        Id = id;
        ClientId = clientId;
        Name = name;
    }

    public string ClientId { get; set; }
    public string Id { get; set; }
    public string? Name { get; set; }
}