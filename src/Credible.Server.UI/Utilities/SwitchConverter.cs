namespace Credible.Server.UI.Utilities;

public class SwitchConverter : DeferredConverter<string, bool?>
{
    public SwitchConverter()
    {
        SetBackward(value => (value ?? false).ToString());
        SetForward(value => bool.TryParse(value, out var boolValue) && boolValue);
    }
}
