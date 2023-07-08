using Credible.Server.DataAccess;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Folders;

public static class FolderExtensions
{
    public static async Task UpdateFolderSortOrder(this ApplicationDbContext dbContext, long? parentId, CancellationToken cancellationToken = default)
    {
        var folders = await dbContext
            .Folders
            .Where(f => f.ParentId == parentId)
            .ToListAsync(cancellationToken);

        for (var i = 0; i < folders.Count; i++)
        {
            folders[i].SortOrder = i;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
