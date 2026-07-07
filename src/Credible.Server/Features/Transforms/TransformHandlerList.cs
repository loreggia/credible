using System.Collections.Concurrent;
using System.Reflection;
using Credible.Server.Infrastructure;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Transforms;
using Credible.Transforms;
using Credible.Transforms.Configuration;
using FluentValidation;
using MediatR;

namespace Credible.Server.Features.Transforms;

public static class TransformHandlerList
{
    private static readonly ConcurrentDictionary<TransformHandlerDefinition, IEnumerable<TransformHandlerOption>?> _optionsCache = new();

    public sealed class Handler : IRequestHandler<TransformHandlerListRequest, ListResponse<TransformHandlerListItem>>
    {
        private readonly ILogger<Handler> _logger;
        private readonly ITransformHandlerProvider _provider;

        public Handler(ITransformHandlerProvider provider, ILogger<Handler> logger)
        {
            _provider = provider;
            _logger = logger;
        }

        public Task<ListResponse<TransformHandlerListItem>> Handle(TransformHandlerListRequest request, CancellationToken cancellationToken)
        {
            var items = new List<TransformHandlerListItem>();

            foreach (var definition in _provider.Definitions)
            {
                if (definition.Type.Value == null)
                {
                    _logger.LogError("Transform handler type '{type}' could not be loaded.", definition.TypeName);
                    continue;
                }

                var options = _optionsCache.GetOrAdd(definition, GetOptions);
                items.Add(new TransformHandlerListItem(definition.Name, options));
            }

            var totalCount = items.Count;

            var filtered = items
                .Filtered(request, f => item => item.Name.Contains(f, StringComparison.InvariantCultureIgnoreCase));
            var paged = filtered
                .OrderBy(x => x.Name)
                .Paged(request)
                .ToList();

            return Task.FromResult(new ListResponse<TransformHandlerListItem>(totalCount, paged));
        }

        private IEnumerable<TransformHandlerOption>? GetOptions(TransformHandlerDefinition definition)
        {
            var optionsType = definition.OptionsType.Value;

            if (optionsType == null)
            {
                return null;
            }

            var options = new List<TransformHandlerOption>();
            var properties = optionsType.GetProperties(BindingFlags.Public | BindingFlags.Instance);

            foreach (var property in properties)
            {
                var propType = property.PropertyType.ToNonNullableType();
                OptionType? optionType = null;
                IEnumerable<OptionEnumValue>? enumValues = null;

                if (propType == typeof(string))
                {
                    optionType = OptionType.String;
                }
                else if (propType == typeof(int) || propType == typeof(long) || propType == typeof(float) || propType == typeof(double))
                {
                    optionType = OptionType.Number;
                }
                else if (propType == typeof(bool))
                {
                    optionType = OptionType.Boolean;
                }
                else if (propType.IsEnum)
                {
                    optionType = OptionType.Enum;
                    enumValues = propType
                        .GetEnumValues()
                        .Cast<int>()
                        .Select(v => new OptionEnumValue(propType.GetEnumName(v)!, v.ToString("D")))
                        .ToList();
                }

                if (optionType == null)
                {
                    _logger.LogInformation("Property '{property}' of type '{propertyType}' is not supported and will be ignored.", property.Name, propType);
                    continue;
                }

                options.Add(new TransformHandlerOption(property.Name, optionType.Value, enumValues));
            }

            return options;
        }
    }

    public sealed class RequestValidator : AbstractValidator<TransformHandlerListRequest>
    {
        public RequestValidator()
        {
            Include(new ListRequestValidator());
        }
    }
}
