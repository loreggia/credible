namespace Credible.Server.UI.Utilities;

public class DoubleToStringConverter : MudBlazor.Converter<double, string>
{
    public DoubleToStringConverter()
    {
        GetFunc = double.Parse!;
        SetFunc = x => x.ToString("D");
    }
}
