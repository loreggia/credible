using FluentValidation;

namespace Credible.Server.Infrastructure;

public class RequestValidator<TRequest>
    where TRequest : notnull
{
    private readonly IEnumerable<IValidator<TRequest>> _validators;

    public RequestValidator(IEnumerable<IValidator<TRequest>> validators)
    {
        _validators = validators;
    }

    public async Task Validate(TRequest request, CancellationToken cancellationToken)
    {
        if (!_validators.Any())
        {
            return;
        }

        foreach (var validator in _validators)
        {
            await validator.ValidateAndThrowAsync(request, cancellationToken);
        }
    }
}
