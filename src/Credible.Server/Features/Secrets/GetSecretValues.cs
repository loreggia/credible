using System.Net;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Secrets;
using FluentValidation;

namespace Credible.Server.Features.Secrets;

/// <summary>
/// Reads the values of several secrets in one request, for the CLI's <c>run</c> and <c>export</c>. Each secret is read
/// by <see cref="GetSecretValue.Handler"/>, so permissions, the environment's fallback to the default value, expiry
/// and the audit of version reads are the same as for a single value; a secret that can't be read gets an error item
/// instead of failing the whole request.
/// </summary>
public static class GetSecretValues
{
    public sealed class Handler : IRequestHandler<GetSecretValuesRequest, GetSecretValuesResponse>
    {
        private readonly GetSecretValue.Handler _getValue;
        private readonly RequestValidator _validator;

        public Handler(GetSecretValue.Handler getValue, RequestValidator validator)
        {
            _getValue = getValue;
            _validator = validator;
        }

        public async Task<GetSecretValuesResponse> HandleAsync(
            GetSecretValuesRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var items = new List<SecretValueItem>(request.Secrets.Count);
            foreach (var secret in request.Secrets)
            {
                items.Add(await GetAsync(secret, request.Environment, cancellationToken));
            }

            return new GetSecretValuesResponse(items);
        }

        private async Task<SecretValueItem> GetAsync(
            SecretValueReference secret,
            string? environment,
            CancellationToken cancellationToken
        )
        {
            try
            {
                var value = await _getValue.HandleAsync(
                    new GetSecretValueRequest(secret.Path, environment, secret.Version),
                    cancellationToken
                );

                return new SecretValueItem(secret.Path, value.Value)
                {
                    Kind = value.Kind,
                    Uid = value.Uid,
                    Version = value.Version,
                    Expiry = value.Expiry,
                };
            }
            // other errors (e.g. of the server) fail the request
            catch (ApiException ex) when (ToError(ex.StatusCode) is { } error)
            {
                return new SecretValueItem(secret.Path, null, error, ex.Message);
            }
            catch (FluentValidation.ValidationException ex)
            {
                return new SecretValueItem(
                    secret.Path,
                    null,
                    SecretValueError.Invalid,
                    string.Join(" ", ex.Errors.Select(e => e.ErrorMessage))
                );
            }
        }
    }

    private static SecretValueError? ToError(HttpStatusCode statusCode) =>
        statusCode switch
        {
            HttpStatusCode.NotFound => SecretValueError.NotFound,
            HttpStatusCode.Forbidden => SecretValueError.Forbidden,
            HttpStatusCode.Gone => SecretValueError.Gone,
            HttpStatusCode.BadRequest => SecretValueError.Invalid,
            _ => null,
        };

    public sealed class RequestValidator : AbstractValidator<GetSecretValuesRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Secrets).NotEmpty();
            RuleFor(x => x.Secrets.Count)
                .LessThanOrEqualTo(GetSecretValuesRequest.MaxSecrets)
                .OverridePropertyName(nameof(GetSecretValuesRequest.Secrets));
            RuleForEach(x => x.Secrets).ChildRules(secret => secret.RuleFor(s => s.Path).NotEmpty());
            RuleFor(x => x.Environment)
                .Must(EnvironmentNames.IsValid)
                .WithMessage(_ => EnvironmentNames.Rule)
                .When(x => x.Environment != null);
        }
    }
}
