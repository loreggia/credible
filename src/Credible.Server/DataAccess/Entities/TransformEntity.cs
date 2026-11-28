namespace Credible.Server.DataAccess.Entities;

public class TransformEntity : Entity
{
    /// <summary>
    /// The folder the transform is stored in; its permissions decide who may read, run and change it.
    /// </summary>
    public FolderEntity Folder { get; set; } = null!;

    public long FolderId { get; set; }

    [Required]
    public string Name { get; set; } = null!;

    public List<TransformStepEntity> Steps { get; set; } = [];
}
