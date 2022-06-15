namespace Credible.Server.UI.Utilities;

public class SwitchConverter : MudBlazor.Converter<string, bool?>
{
    public SwitchConverter()
    {
        GetFunc = value => (value ?? false).ToString();
        SetFunc = value => bool.TryParse(value, out var boolValue) && boolValue;
    }
}
