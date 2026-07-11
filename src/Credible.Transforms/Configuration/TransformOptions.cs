namespace Credible.Transforms.Configuration;

public class TransformOptions
{
    public TransformOptions()
    {
        Definitions = [];
    }

    public List<TransformHandlerDefinition> Definitions { get; set; }
}
