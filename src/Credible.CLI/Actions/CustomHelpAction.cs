using System.CommandLine.Help;
using Spectre.Console;

namespace Credible.CLI.Actions;

public class CustomHelpAction : SynchronousCommandLineAction
{
    private readonly HelpAction _defaultHelp;

    public CustomHelpAction(HelpAction action)
    {
        _defaultHelp = action;
    }

    public override int Invoke(ParseResult parseResult)
    {
        Banner.Write(AnsiConsole.Console);
        return _defaultHelp.Invoke(parseResult);
    }
}
