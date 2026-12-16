namespace Credible.CLI.Commands;

public sealed class FolderCommand : Command
{
    public FolderCommand(IServiceProvider serviceProvider)
        : base(Globals.Commands.Folder, "Folder handling")
    {
        Add(ListCommands.Folders(serviceProvider));
        Add(FolderChangeCommands.Create(serviceProvider));
        Add(FolderChangeCommands.Delete(serviceProvider));
        Add(FolderChangeCommands.Rename(serviceProvider));
        Add(FolderChangeCommands.Move(serviceProvider));
    }
}
