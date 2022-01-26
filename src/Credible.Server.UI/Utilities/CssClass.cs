using System.Text;

namespace Credible.Server.UI.Utilities;

public sealed class CssClass
{
    private readonly StringBuilder _stringBuilder;

    private CssClass()
    {
        _stringBuilder = new StringBuilder();
    }

    private CssClass(string value)
    {
        _stringBuilder = new StringBuilder(value);
    }

    public static CssClass Create(string value)
    {
        return new CssClass(value);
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

    public CssClass Add(string value)
    {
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
