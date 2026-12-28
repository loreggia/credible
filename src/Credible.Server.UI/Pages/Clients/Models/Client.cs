using System.ComponentModel.DataAnnotations;
using Credible.Shared.Models.Clients;

namespace Credible.Server.UI.Pages.Clients.Models;

public class Client
{
    public string? Id { get; init; }

    [Required(
        ErrorMessageResourceType = typeof(ValidationTexts),
        ErrorMessageResourceName = nameof(ValidationTexts.NameRequired)
    )]
    public string? Name { get; set; }

    /// <summary>
    /// The public keys the client authenticates with.
    /// </summary>
    public IReadOnlyList<ClientKeyInfo> Keys { get; init; } = [];

    /// <summary>
    /// How many federated credentials the client has.
    /// </summary>
    public int FederatedCredentialCount { get; init; }
}
