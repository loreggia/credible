namespace Credible.CLI.Update;

/// <summary>
/// Where the CLI runs, for the update hint and the update's notes.
/// </summary>
public static class UpdateEnvironment
{
    /// <summary>
    /// Set in the image <c>loreggia/credible-cli</c> (<c>build/credible-cli.Dockerfile</c>).
    /// </summary>
    public const string ContainerVariable = "CREDIBLE_CLI_CONTAINER";

    /// <summary>
    /// The variables CI systems set in their jobs: the common <c>CI</c> and those of systems that don't set it.
    /// </summary>
    private static readonly string[] CiVariables =
    [
        "CI",
        "TF_BUILD",
        "GITHUB_ACTIONS",
        "GITLAB_CI",
        "JENKINS_URL",
        "TEAMCITY_VERSION",
        "BUILDKITE",
        "BITBUCKET_BUILD_NUMBER",
        "CODEBUILD_BUILD_ID",
        "CIRCLECI",
        "APPVEYOR",
        "DRONE",
    ];

    public static bool IsCi(ICliEnvironment environment) =>
        CiVariables.Any(name => IsSet(environment.GetEnvironmentVariable(name)));

    public static bool IsContainerImage(ICliEnvironment environment) =>
        IsSet(environment.GetEnvironmentVariable(ContainerVariable));

    /// <summary>
    /// Whether a variable is set to something other than empty, <c>0</c> or <c>false</c>.
    /// </summary>
    public static bool IsSet(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && value.Trim() != "0"
        && !string.Equals(value.Trim(), "false", StringComparison.OrdinalIgnoreCase);
}
