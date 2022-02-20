using System.Text.Json;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Credible.Server.Infrastructure
{
    public class MultipartJsonModelBinder : IModelBinder
    {
        private static readonly JsonSerializerOptions DefaultSerializerOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };

        public MultipartJsonModelBinder(JsonSerializerOptions? serializerOptions = null)
        {
            SerializerOptions = serializerOptions;
        }

        public JsonSerializerOptions? SerializerOptions { get; set; }

        public Task BindModelAsync(ModelBindingContext bindingContext)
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
                    var result = JsonSerializer.Deserialize(valueAsString, bindingContext.ModelType, SerializerOptions ?? DefaultSerializerOptions);
                    if (result != null)
                    {
                        bindingContext.Result = ModelBindingResult.Success(result);
                        return Task.CompletedTask;
                    }
                }
            }

            return Task.CompletedTask;
        }
    }
}
