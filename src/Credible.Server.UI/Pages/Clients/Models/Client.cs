using System.ComponentModel.DataAnnotations;

namespace Credible.Server.UI.Pages.Clients.Models;

public class Client
{
    public string? ClientId { get; init; }

    public string? Id { get; init; }

    [Required]
    public string? Name { get; set; }
}
