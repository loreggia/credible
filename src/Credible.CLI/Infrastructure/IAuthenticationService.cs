namespace Credible.CLI.Infrastructure;

public interface IAuthenticationService
{
    Task<string> GetAccessTokenAsync();
}
