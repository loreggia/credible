namespace Credible.Server.Infrastructure
{
    [AttributeUsage(AttributeTargets.Parameter)]
    public class FromMultipartJsonAttribute : ModelBinderAttribute
    {
        public FromMultipartJsonAttribute()
            : base(typeof(MultipartJsonModelBinder))
        {
        }
    }
}
