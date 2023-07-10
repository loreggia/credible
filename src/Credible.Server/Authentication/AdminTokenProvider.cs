using Credible.Shared;

namespace Credible.Server.Authentication;

public class AdminTokenProvider : IAdminTokenProvider
{
    public AdminTokenProvider()
    {
        Token = RandomStringGenerator.GetString(32);
    }

    public string Token { get; }
}
