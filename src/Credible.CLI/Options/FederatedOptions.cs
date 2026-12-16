using Credible.CLI.Configuration;
using Credible.CLI.Infrastructure.Federation;

namespace Credible.CLI.Options;

/// <summary>
/// <c>--federated</c>: authenticate the client with the CI job's OIDC id token instead of a key.
/// </summary>
public sealed class FederatedOption : Option<string>
{
    public FederatedOption(IServiceProvider serviceProvider)
        : base(Globals.GlobalOptions.Federated)
    {
        Description =
            "Authenticate the client with the CI job's id token instead of a key: github, gitlab, azure, bitbucket, "
            + $"teamcity, or auto to detect the CI system (overrides {AuthenticationOptions.FederatedVariable})";
        Arity = ArgumentArity.ZeroOrOne;
        Recursive = true;
        AcceptOnlyFromAmong(CiTokenProviders.Names);

        Validators.Add(result =>
        {
            serviceProvider.UpdateConfiguration(
                result.GetValue(this),
                $"{AuthenticationOptions.Section}:{nameof(AuthenticationOptions.Federated)}"
            );
        });
    }
}

/// <summary>
/// <c>--federated-audience</c>: the audience to request the CI job's id token for.
/// </summary>
public sealed class FederatedAudienceOption : Option<string>
{
    public FederatedAudienceOption(IServiceProvider serviceProvider)
        : base(Globals.GlobalOptions.FederatedAudience)
    {
        Description =
            "The audience to request the GitHub Actions id token for (overrides "
            + $"{AuthenticationOptions.FederatedAudienceVariable}) [default: the server's issuer]";
        Arity = ArgumentArity.ZeroOrOne;
        Recursive = true;

        Validators.Add(result =>
        {
            serviceProvider.UpdateConfiguration(
                result.GetValue(this),
                $"{AuthenticationOptions.Section}:{nameof(AuthenticationOptions.FederatedAudience)}"
            );
        });
    }
}

/// <summary>
/// <c>--federated-service-connection</c>: the Azure DevOps service connection to request the id token for.
/// </summary>
public sealed class FederatedServiceConnectionOption : Option<string>
{
    public FederatedServiceConnectionOption(IServiceProvider serviceProvider)
        : base(Globals.GlobalOptions.FederatedServiceConnection)
    {
        Description = "The ID of the Azure DevOps service connection to request the id token for";
        Arity = ArgumentArity.ZeroOrOne;
        Recursive = true;

        Validators.Add(result =>
        {
            serviceProvider.UpdateConfiguration(
                result.GetValue(this),
                $"{AuthenticationOptions.Section}:{nameof(AuthenticationOptions.FederatedServiceConnection)}"
            );
        });
    }
}
