using Credible.Server.DataAccess;
using Credible.Server.Features.Folders;
using Credible.Server.Features.Secrets;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Secrets;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Tests.Features.Secrets;

internal static class SecretTestData
{
    public static async Task<CreateFolderResponse> CreateFolderAsync(this IServiceProvider serviceProvider, string name)
    {
        var handler = serviceProvider.GetRequiredService<CreateFolder.Handler>();
        return await handler.HandleAsync(new CreateFolderRequest(name, null, null));
    }

    /// <summary>
    /// Creates a secret, optionally with the test file from <see cref="Utils.CreateTestFileCollection"/>, and returns
    /// its UID and the UIDs of its files.
    /// </summary>
    public static async Task<(Guid Uid, List<Guid> FileUids)> CreateSecretAsync(
        this IServiceProvider serviceProvider,
        Guid folderUid,
        string name,
        bool withFile = false
    )
    {
        var handler = serviceProvider.GetRequiredService<CreateSecret.Handler>();
        var request = new CreateSecretRequest(folderUid, name, "Value");
        if (withFile)
        {
            request.Files = Utils.CreateTestFileCollection();
        }

        var response = await handler.HandleAsync(request);

        var dbContext = serviceProvider.GetRequiredService<ApplicationDbContext>();
        var fileUids = await dbContext
            .SecretFiles.Where(f => f.Secret.Uid == response.Uid)
            .Select(f => f.Uid)
            .ToListAsync();

        return (response.Uid, fileUids);
    }
}
