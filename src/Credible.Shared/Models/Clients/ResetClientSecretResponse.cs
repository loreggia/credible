using Credible.Shared.Transport;

namespace Credible.Shared.Models.Clients;

public sealed record ResetClientSecretResponse([property: Sensitive] string Secret);
