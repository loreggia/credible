namespace Credible.Shared.Models.Transforms;

public record TransformHandlerOption(string Name, OptionType Type, IEnumerable<OptionEnumValue>? EnumValues);

public record TransformHandlerListItem(string Name, IEnumerable<TransformHandlerOption>? Options);
