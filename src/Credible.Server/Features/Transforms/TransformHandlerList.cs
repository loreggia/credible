using System.Collections.Concurrent;
using System.Reflection;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Transforms;
using Credible.Transforms;
using Credible.Transforms.Configuration;
using FluentValidation;

namespace Credible.Server.Features.Transforms;

public static class TransformHandlerList
{
    private static readonly ConcurrentDictionary<
        TransformHandlerDefinition,
        IEnumerable<TransformHandlerOption>?
    > _optionsCache = new();

    public sealed class Handler : IRequestHandler<TransformHandlerListRequest, ListResponse<TransformHandlerListItem>>
    {
        private readonly IPermissionService _permissionService;
        private readonly ILogger<Handler> _logger;
        private readonly ITransformHandlerProvider _provider;
        private readonly RequestValidator _validator;

        public Handler(
            IPermissionService permissionService,
            ITransformHandlerProvider provider,
            ILogger<Handler> logger,
            RequestValidator validator
        )
        {
            _permissionService = permissionService;
            _provider = provider;
            _logger = logger;
            _validator = validator;
        }

        public async Task<ListResponse<TransformHandlerListItem>> HandleAsync(
            TransformHandlerListRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _permissionService.RequireAreaPermissionAsync(
                PermissionArea.Transforms,
                PermissionLevel.Read,
                cancellationToken
            );

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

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

            var filtered = items
                .Filtered(request, f => item => item.Name.Contains(f, StringComparison.InvariantCultureIgnoreCase))
                .ToList();
            var totalCount = filtered.Count;
            var paged = filtered.OrderBy(x => x.Name).Paged(request).ToList();

            return new ListResponse<TransformHandlerListItem>(totalCount, paged);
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
                else if (
                    propType == typeof(int)
                    || propType == typeof(long)
                    || propType == typeof(float)
                    || propType == typeof(double)
                )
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
                    _logger.LogInformation(
                        "Property '{property}' of type '{propertyType}' is not supported and will be ignored.",
                        property.Name,
                        propType
                    );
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
