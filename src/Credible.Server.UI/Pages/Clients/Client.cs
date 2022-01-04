using System.ComponentModel.DataAnnotations;

namespace Credible.Server.UI.Pages.Clients;

public class Client
{
    public string? ClientId { get; set; }

    public string? Id { get; set; }

    public bool IsBuiltIn { get; set; }

    [Required]
    public string? Name { get; set; }
}
