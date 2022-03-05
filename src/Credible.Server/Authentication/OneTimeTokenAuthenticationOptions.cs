using Microsoft.AspNetCore.Authentication;

namespace Credible.Server.Authentication;

public class OneTimeTokenAuthenticationOptions : AuthenticationSchemeOptions
{
    public OneTimeTokenAuthenticationOptions()
    {
        ParameterName = "token";
    }

    public string ParameterName { get; set; }
}
