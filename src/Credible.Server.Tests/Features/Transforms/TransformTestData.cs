using Credible.Server.DataAccess;
using Credible.Server.Features.Folders;
using Credible.Server.Features.Transforms;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Transforms;
using Credible.Transforms;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Tests.Features.Transforms;

internal static class TransformTestData
{
    /// <summary>
    /// The root folder <see cref="CreateTransformAsync(IServiceProvider, string, CreateTransformRequest.TransformStep[])"/> creates its transforms in.
    /// </summary>
    public const string FolderName = "Transforms";

    public static CreateTransformRequest.TransformStep TextStep(string name, string expression, string value) =>
        new(
            name,
            TransformsGlobals.HandlerNames.Text,
            new Dictionary<string, string?> { ["Expression"] = expression, ["Value"] = value }
        );

    /// <summary>
    /// Creates a transform in the root folder <see cref="FolderName"/>, which is created by the current user if
    /// needed.
    /// </summary>
    /// <param name="serviceProvider">The test's services.</param>
    /// <param name="name">The transform's name.</param>
    /// <param name="steps">The steps.</param>
    public static async Task<CreateTransformResponse> CreateTransformAsync(
        this IServiceProvider serviceProvider,
        string name,
        params CreateTransformRequest.TransformStep[] steps
    )
    {
        var folderUid = await serviceProvider.EnsureFolderAsync(FolderName);
        return await serviceProvider.CreateTransformAsync(folderUid, name, steps);
    }

    /// <summary>
    /// Creates a transform in a folder.
    /// </summary>
    /// <param name="serviceProvider">The test's services.</param>
    /// <param name="folderUid">The folder.</param>
    /// <param name="name">The transform's name.</param>
    /// <param name="steps">The steps.</param>
    public static async Task<CreateTransformResponse> CreateTransformAsync(
        this IServiceProvider serviceProvider,
        Guid folderUid,
        string name,
        params CreateTransformRequest.TransformStep[] steps
    )
    {
        var handler = serviceProvider.GetRequiredService<CreateTransform.Handler>();
        return await handler.HandleAsync(new CreateTransformRequest(folderUid, name, steps));
    }

    /// <summary>
    /// Gets a folder by its path, creating the missing folders as the current user.
    /// </summary>
    /// <param name="serviceProvider">The test's services.</param>
    /// <param name="path">The folder's path, e.g. <c>Apps/Web</c>.</param>
    public static async Task<Guid> EnsureFolderAsync(this IServiceProvider serviceProvider, string path)
    {
        var dbContext = serviceProvider.GetRequiredService<ApplicationDbContext>();
        var createFolder = serviceProvider.GetRequiredService<CreateFolder.Handler>();

        Guid? parentUid = null;
        long? parentId = null;
        foreach (var name in path.Split('/'))
        {
            var folder = await dbContext
                .Folders.Where(f => f.ParentId == parentId && f.Name == name)
                .Select(f => new { f.Id, f.Uid })
                .FirstOrDefaultAsync();
            if (folder == null)
            {
                var created = await createFolder.HandleAsync(new CreateFolderRequest(name, parentUid, null));
                folder = await dbContext
                    .Folders.Where(f => f.Uid == created.Uid)
                    .Select(f => new { f.Id, f.Uid })
                    .SingleAsync();
            }

            parentUid = folder.Uid;
            parentId = folder.Id;
        }

        return parentUid!.Value;
    }
}
