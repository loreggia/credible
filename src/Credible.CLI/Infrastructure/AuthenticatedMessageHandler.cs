using System.Net.Http.Headers;

namespace Credible.CLI.Infrastructure;

public class AuthenticatedMessageHandler : DelegatingHandler
{
    private readonly IAuthenticationService _authenticationService;

    public AuthenticatedMessageHandler(IAuthenticationService authenticationService)
    {
        _authenticationService = authenticationService;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        var token = (await _authenticationService.GetAccessTokenAsync(cancellationToken)).Value;
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await base.SendAsync(request, cancellationToken);
    }
}
