using System.Collections.Concurrent;
using System.Reflection;
using Credible.Shared.Models;
using Credible.Shared.Models.Transforms;
using Credible.Transforms;
using MediatR;

namespace Credible.Server.Features.Transforms;

public static class TransformHandlerList
{
    private static readonly ConcurrentDictionary<Type, IEnumerable<TransformHandlerOption>> _optionsCache = new();

    public sealed class Handler : IRequestHandler<TransformHandlerListRequest, TransformHandlerListResponse>
    {
        private readonly ILogger<Handler> _logger;
        private readonly ITransformHandlerProvider _provider;

        public Handler(ITransformHandlerProvider provider, ILogger<Handler> logger)
        {
            _provider = provider;
            _logger = logger;
        }

        public Task<TransformHandlerListResponse> Handle(TransformHandlerListRequest request, CancellationToken cancellationToken)
        {
            var items = new List<TransformHandlerListItem>();

            foreach (var definition in _provider.Definitions)
            {
                var type = definition.Type.Value;

                if (type == null)
                {
                    _logger.LogError("Transform handler type '{type}' could not be loaded.", definition.TypeName);
                    continue;
                }

                var options = _optionsCache.GetOrAdd(type, t => GetOptions(t));
                items.Add(new TransformHandlerListItem(definition.Name, options));
            }

            return Task.FromResult(new TransformHandlerListResponse(items));
        }

        private IEnumerable<TransformHandlerOption> GetOptions(Type type)
        {
            var options = new List<TransformHandlerOption>();
            var genericHandlerInterface = typeof(ITransformHandler<>);

            var handlerInterface = Array.Find(type.GetInterfaces(), i => i.GetGenericTypeDefinition() == genericHandlerInterface);

            if (handlerInterface == null)
            {
                return options;
            }

            var optionsType = handlerInterface.GetGenericArguments()[0];

            var properties = optionsType.GetProperties(BindingFlags.Public | BindingFlags.Instance);

            foreach (var property in properties)
            {
                var propType = property.PropertyType.IsGenericType && property.PropertyType.GetGenericTypeDefinition() == typeof(Nullable<>)
                    ? property.PropertyType.GenericTypeArguments[0]
                    : property.PropertyType;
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
}
