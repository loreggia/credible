using System.Text;

namespace Credible.Server.UI.Utilities;

public sealed class CssClass
{
    private readonly StringBuilder _stringBuilder;

    private CssClass(params string?[] classes)
    {
        _stringBuilder = new StringBuilder(string.Join(' ', classes.Where(c => c is not null)));
    }

    public static CssClass Create(params string?[] classes)
    {
        return new CssClass(classes);
    }

    public static CssClass Create(string value, bool condition)
    {
        return condition ? new CssClass(value) : new CssClass();
    }

    public static CssClass Empty()
    {
        return new CssClass();
    }

    public static implicit operator string(CssClass cssClass)
    {
        return cssClass.ToString();
    }

    public CssClass Add(params string?[] classes)
    {
        foreach (var cls in classes)
        {
            Add(cls);
        }

        return this;
    }

    public CssClass Add(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return this;
        }

        _stringBuilder
            .Append(' ')
            .Append(value);

        return this;
    }

    public CssClass Add(string value, bool condition)
    {
        if (condition)
        {
            Add(value);
        }

        return this;
    }

    public override string ToString()
    {
        return _stringBuilder.ToString();
    }
}
