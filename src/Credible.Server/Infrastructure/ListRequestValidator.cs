using Credible.Shared.Models;
using FluentValidation;

namespace Credible.Server.Infrastructure
{
    public sealed class ListRequestValidator : AbstractValidator<IListRequest>
    {
        public ListRequestValidator()
        {
            RuleFor(r => r.PageIndex).GreaterThanOrEqualTo(0);
            RuleFor(r => r.PageSize).GreaterThanOrEqualTo(0);
        }
    }
}
