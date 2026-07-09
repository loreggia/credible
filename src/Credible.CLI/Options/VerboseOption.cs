namespace Credible.CLI.Options;

public sealed class VerboseOption : Option<bool>
{
    public VerboseOption(IServiceProvider serviceProvider)
        : base(Globals.GlobalOptions.Verbose, Globals.GlobalOptions.VerboseAlias)
    {
        Description = "Show verbose logging output";
        Arity = ArgumentArity.ZeroOrOne;
        Recursive = true;

        Validators.Add(result =>
        {
            if (result.GetValue(this))
            {
                serviceProvider.UpdateConfiguration("Information", "Logging:LogLevel:Default");
            }
        });
    }
}
