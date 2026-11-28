using Credible.Server.Features.Folders;
using Credible.Server.Features.Secrets;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Secrets;

namespace Credible.Server.Tests.Features.Secrets;

internal static class SecretTestData
{
    public static async Task<CreateFolderResponse> CreateFolderAsync(this IServiceProvider serviceProvider, string name)
    {
        var handler = serviceProvider.GetRequiredService<CreateFolder.Handler>();
        return await handler.HandleAsync(new CreateFolderRequest(name, null, null));
    }

    /// <summary>
    /// Creates a value secret with the value <c>Value</c>, or a file secret with the test file from
    /// <see cref="Utils.CreateTestFileCollection"/>, and returns its UID.
    /// </summary>
    public static async Task<Guid> CreateSecretAsync(
        this IServiceProvider serviceProvider,
        Guid folderUid,
        string name,
        bool withFile = false
    )
    {
        var handler = serviceProvider.GetRequiredService<CreateSecret.Handler>();
        var request = withFile
            ? new CreateSecretRequest(folderUid, name, null, null, SecretKind.File)
            {
                Files = Utils.CreateTestFileCollection(),
            }
            : new CreateSecretRequest(folderUid, name, "Value");

        return (await handler.HandleAsync(request)).Uid;
    }
}
