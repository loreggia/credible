using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Shared.Models;

namespace Credible.Server.Features.Secrets;

public static class FileUploadExtensions
{
    public static async Task HandleSecretFileUpload(
        this IFileUploadRequest request,
        ApplicationDbContext dbContext,
        SecretEntity secret,
        CancellationToken cancellationToken
    )
    {
        if (request.Files is not IFormFileCollection files)
        {
            return;
        }

        if (files.Count > 0)
        {
            await using var ms = new MemoryStream();
            foreach (var formFile in files)
            {
                ms.SetLength(0);
                await formFile.CopyToAsync(ms, cancellationToken);
                var file = new SecretFileEntity
                {
                    Secret = secret,
                    Name = formFile.FileName,
                    ContentType = formFile.ContentType,
                    Content = ms.ToArray(),
                };
                await dbContext.SecretFiles.AddAsync(file, cancellationToken);
            }
        }
    }
}
