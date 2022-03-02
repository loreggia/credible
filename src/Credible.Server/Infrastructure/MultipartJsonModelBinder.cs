using System.Text.Json;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Credible.Server.Infrastructure;

public class MultipartJsonModelBinderProvider : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext context)
    {
        if (context.Metadata.BinderType == typeof(MultipartJsonModelBinder))
        {
            var propertyBinders = context.Metadata.Properties.ToDictionary(p => p.Name!, context.CreateBinder);
            return new MultipartJsonModelBinder(propertyBinders);
        }

        return null;
    }
}

public class MultipartJsonModelBinder : IModelBinder
{
    private readonly IDictionary<string, IModelBinder> _propertyBinders;

    public MultipartJsonModelBinder(IDictionary<string, IModelBinder> propertyBinders)
    {
        _propertyBinders = propertyBinders;
    }

    public static JsonSerializerOptions DefaultSerializerOptions { get; } = new() { PropertyNameCaseInsensitive = true };

    public async Task BindModelAsync(ModelBindingContext bindingContext)
    {
        // Check the value sent in
        var valueProviderResult = bindingContext.ValueProvider.GetValue(bindingContext.ModelName);
        if (valueProviderResult != ValueProviderResult.None)
        {
            bindingContext.ModelState.SetModelValue(bindingContext.ModelName, valueProviderResult);

            // Attempt to convert the input value
            var valueAsString = valueProviderResult.FirstValue;
            if (valueAsString != null)
            {
                var result = JsonSerializer.Deserialize(valueAsString, bindingContext.ModelType, DefaultSerializerOptions);
                if (result != null)
                {
                    bindingContext.Model = result;
                    bindingContext.Result = ModelBindingResult.Success(result);
                }
            }
        }

        if (!bindingContext.Result.IsModelSet && bindingContext.ModelType.IsNonNullableReferenceType())
        {
            bindingContext.Model = Activator.CreateInstance(bindingContext.ModelType);
        }

        foreach (var property in bindingContext.ModelMetadata.Properties)
        {
            if (property.IsReadOnly)
            {
                continue;
            }

            var propertyBinder = _propertyBinders[property.Name!];
            object? propertyModel = null;
            if (property.PropertyGetter != null &&
                property.IsComplexType &&
                !property.ModelType.IsArray)
            {
                propertyModel = property.PropertyGetter(bindingContext.Model!);
            }
            var fieldName = property.BinderModelName ?? property.PropertyName!;
            ModelBindingResult result;
            using (bindingContext.EnterNestedScope(property, fieldName, fieldName, propertyModel))
            {
                await propertyBinder.BindModelAsync(bindingContext);
                result = bindingContext.Result;
            }

            if (result.IsModelSet)
            {
                property.PropertySetter!(bindingContext.Model!, result.Model);
            }
        }

        bindingContext.Result = ModelBindingResult.Success(bindingContext.Model);
    }
}
