namespace Credible.CLI.Options;

public static class OptionExtensions
{
    public static Option<T> IsRequired<T>(this Option<T> option, bool isRequired = true)
    {
        option.IsRequired = isRequired;
        return option;
    }

    public static Option<T> WithAlias<T>(this Option<T> option, string alias)
    {
        option.AddAlias(alias);
        return option;
    }
}
