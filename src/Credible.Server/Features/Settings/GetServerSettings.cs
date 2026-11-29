using Credible.Server.Infrastructure;
using Credible.Shared.Models.Settings;
using Microsoft.Extensions.Options;
using AuthenticationOptions = Credible.Server.Authentication.AuthenticationOptions;

namespace Credible.Server.Features.Settings;

/// <summary>
/// Gets the server settings that the UI needs before the user signs in.
/// </summary>
public static class GetServerSettings
{
    public sealed class Handler : IRequestHandler<ServerSettingsResponse>
    {
        private readonly IOptionsSnapshot<AuthenticationOptions> _authenticationOptions;

        /// <summary>
        /// Creates the handler.
        /// </summary>
        /// <param name="authenticationOptions">The authentication options.</param>
        public Handler(IOptionsSnapshot<AuthenticationOptions> authenticationOptions)
        {
            _authenticationOptions = authenticationOptions;
        }

        public Task<ServerSettingsResponse> HandleAsync(CancellationToken cancellationToken = default)
        {
            var options = _authenticationOptions.Value;
            return Task.FromResult(new ServerSettingsResponse(options.AllowRegistration));
        }
    }
}
