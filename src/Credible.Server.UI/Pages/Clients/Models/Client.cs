using System.ComponentModel.DataAnnotations;

namespace Credible.Server.UI.Pages.Clients.Models;

public class Client
{
    public string? ClientId { get; set; }

    public string? Id { get; set; }

    [Required]
    public string? Name { get; set; }
}
