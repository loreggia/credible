using System.Net;

namespace Credible.Shared.Models;

public sealed record ErrorResponse(HttpStatusCode StatusCode, string Message);
