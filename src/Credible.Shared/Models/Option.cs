namespace Credible.Shared.Models;

public enum OptionType
{
    String = 0,
    Number = 1,
    Boolean = 2,
    Enum = 3,
}

public record Option(string Name, OptionType Type);

public record OptionValue(string Name, string? Value);

public record OptionEnumValue(string Name, string? Value);
