namespace Credible.Shared.Extensions
{
    public static class TypeExtensions
    {
        public static Type? GetBaseType(this Type? type, Type baseType)
        {
            while (type != null && type != typeof(object))
            {
                var cur = type.IsGenericType ? type.GetGenericTypeDefinition() : type;
                if (baseType == cur)
                {
                    return type;
                }
                type = type.BaseType;
            }

            return null;
        }
    }
}
