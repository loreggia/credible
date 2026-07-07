namespace Credible.Server.UI.Utilities;

public class DoubleToStringConverter : MudBlazor.DeferredConverter<double, string>
{
    public DoubleToStringConverter()
    {
        Set(x => x.ToString("D"), double.Parse);
    }
}
