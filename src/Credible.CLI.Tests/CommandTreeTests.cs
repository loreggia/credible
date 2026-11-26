using System.CommandLine;
using Microsoft.Extensions.DependencyInjection;

namespace Credible.CLI.Tests;

public class CommandTreeTests
{
    public static IEnumerable<Func<CommandCase>> Commands()
    {
        using var serviceProvider = new ServiceCollection().BuildServiceProvider();
        var root = Program.CreateRootCommand(serviceProvider);
        return Descendants(root).Select(c => (Func<CommandCase>)(() => new CommandCase(c)));
    }

    [Test]
    [MethodDataSource(nameof(Commands))]
    public async Task OptionTokens_AreUnique(CommandCase testCase)
    {
        var command = testCase.Command;

        // the command's own options, plus the recursive options of its ancestors (e.g. --server, --verbose)
        var options = command
            .Options.Concat(Ancestors(command).SelectMany(a => a.Options.Where(o => o.Recursive)))
            .Distinct()
            .ToList();

        var duplicates = options
            .SelectMany(o => o.Aliases.Append(o.Name).Select(token => (token, option: o.Name)))
            .GroupBy(t => t.token)
            .Where(g => g.Count() > 1)
            .Select(g => $"{g.Key}: {string.Join(", ", g.Select(t => t.option))}")
            .ToList();

        await Assert.That(duplicates).IsEmpty();
    }

    [Test]
    [MethodDataSource(nameof(Commands))]
    public async Task SubcommandTokens_AreUnique(CommandCase testCase)
    {
        var command = testCase.Command;

        var duplicates = command
            .Subcommands.SelectMany(c => c.Aliases.Append(c.Name))
            .GroupBy(token => token)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        await Assert.That(duplicates).IsEmpty();
    }

    /// <summary>
    /// A command of the CLI, shown as its path in the test names.
    /// </summary>
    public sealed record CommandCase(Command Command)
    {
        public override string ToString() =>
            string.Join(
                ' ',
                Ancestors(Command).Reverse().Append(Command).Select(c => c is RootCommand ? "credible" : c.Name)
            );
    }

    private static IEnumerable<Command> Descendants(Command command) =>
        command.Subcommands.SelectMany(Descendants).Prepend(command);

    private static IEnumerable<Command> Ancestors(Command command)
    {
        for (var parent = command.Parents.OfType<Command>().FirstOrDefault(); parent is not null; )
        {
            yield return parent;
            parent = parent.Parents.OfType<Command>().FirstOrDefault();
        }
    }
}
