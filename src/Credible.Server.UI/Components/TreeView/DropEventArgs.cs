namespace Credible.Server.UI.Components.TreeView;

public record DropEventArgs<T>(T DroppedItem, T TargetItem, DropTargetRelation Target);
