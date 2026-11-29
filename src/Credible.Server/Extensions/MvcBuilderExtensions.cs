using Credible.Server.Infrastructure;

namespace Credible.Server.Extensions;

public static class MvcBuilderExtensions
{
    /// <summary>
    /// Refuses request bodies with a <c>null</c> where the request DTO doesn't allow one (see
    /// <see cref="RequestJson"/>), and answers those and the other model binding errors with an
    /// <see cref="Credible.Shared.Models.ErrorResponse"/>.
    /// </summary>
    /// <param name="builder">The MVC builder.</param>
    public static IMvcBuilder AddCredibleApiJson(this IMvcBuilder builder)
    {
        builder.Services.Configure<MvcOptions>(x =>
            x.ModelBinderProviders.Insert(0, new MultipartJsonModelBinderProvider())
        );
        builder.AddJsonOptions(x =>
        {
            RequestJson.Configure(x.JsonSerializerOptions);
            // keeps the JsonException in the model state, so InvalidModelStateResponse can describe it
            x.AllowInputFormatterExceptionMessages = false;
        });
        builder.ConfigureApiBehaviorOptions(x => x.InvalidModelStateResponseFactory = InvalidModelStateResponse.Create);
        return builder;
    }
}
