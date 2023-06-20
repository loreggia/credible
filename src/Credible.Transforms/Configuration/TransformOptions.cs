namespace Credible.Transforms.Configuration;

public class TransformOptions
{
    public TransformOptions()
    {
        Definitions = new List<TransformHandlerDefinition>();
    }

    public List<TransformHandlerDefinition> Definitions { get; set; }
}
