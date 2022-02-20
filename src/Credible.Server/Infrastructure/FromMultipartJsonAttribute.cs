namespace Credible.Server.Infrastructure
{
    /// <summary>
    /// Attribute for binding a model from multipart form data JSON.
    /// </summary>
    /// <remarks>
    /// https://stackoverflow.com/a/46344854/1511066
    /// </remarks>
    [AttributeUsage(AttributeTargets.Parameter)]
    public class FromMultipartJsonAttribute : ModelBinderAttribute
    {
        public FromMultipartJsonAttribute()
            : base(typeof(MultipartJsonModelBinder))
        {
        }
    }
}
