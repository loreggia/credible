using System.Text;
using Credible.CLI.Api;
using Credible.Shared.Models.Search;

namespace Credible.CLI.Commands;

/// <summary>
/// Searches the folders, secrets and transforms the client can read and writes one path per line to stdout, e.g.
/// <c>credible search "is:expiring env:production"</c> in a scheduled pipeline. Secrets are never found by value.
/// </summary>
public sealed class SearchCommand : Command
{
    public static readonly Argument<string> QueryArgument = new("query")
    {
        Description =
            "Words the name or path contains, and operators: type:, in:, env:, is: (active, expiring, expired, revoked), "
            + "expires:<14d, updated:<30d, by:; a leading '-' negates one",
    };

    public static readonly Option<int> TakeOption = new("--take")
    {
        Description = $"The most results per type (1–{SearchRequest.MaxTake})",
        DefaultValueFactory = _ => SearchRequest.MaxTake,
    };

    public SearchCommand(IServiceProvider serviceProvider)
        : base(Globals.Commands.Search, "Searches what the client can read and prints the paths, one per line")
    {
        Add(QueryArgument);
        Add(TakeOption);

        SetAction(serviceProvider.GetCommandAction<SearchAction>());
    }

    public sealed class SearchAction : CliCommandAction
    {
        private readonly IApiClient _apiClient;
        private readonly ICliEnvironment _environment;
        private readonly ILogger<SearchAction> _logger;

        public SearchAction(IApiClient apiClient, ICliEnvironment environment, ILogger<SearchAction> logger)
            : base(logger)
        {
            _apiClient = apiClient;
            _environment = environment;
            _logger = logger;
        }

        protected override async Task<int> ExecuteAsync(ParseResult parseResult, CancellationToken ct)
        {
            var query = parseResult.GetRequiredValue(QueryArgument);
            var take = parseResult.GetValue(TakeOption);

            // the same parser as the server's, so a typo fails before the request
            if (!SearchQueryParser.TryParse(query, out _, out var error))
            {
                _logger.LogError("Invalid query: {Error}", error);
                return Globals.ExitCodes.InvalidArgument;
            }

            if (take is < 1 or > SearchRequest.MaxTake)
            {
                _logger.LogError("--take must be between 1 and {Max}.", SearchRequest.MaxTake);
                return Globals.ExitCodes.InvalidArgument;
            }

            var response = await _apiClient.SearchAsync(query, take, ct);

            await using var stdout = new StreamWriter(_environment.OpenStandardOutput(), new UTF8Encoding(false));
            foreach (var group in response.Groups)
            {
                foreach (var result in group.Items)
                {
                    await stdout.WriteAsync((result.Path ?? result.Name) + "\n");
                }

                if (group.TotalCount > group.Items.Count)
                {
                    _logger.LogWarning(
                        "{More} more results of type {Type}; narrow the query or raise --take.",
                        group.TotalCount - group.Items.Count,
                        group.Type
                    );
                }
            }

            return Globals.ExitCodes.Success;
        }
    }
}
