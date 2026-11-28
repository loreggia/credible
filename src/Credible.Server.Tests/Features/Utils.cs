using System.Text;
using Credible.Shared.Models.Secrets;
using Microsoft.AspNetCore.Http;

namespace Credible.Server.Tests.Features;

public static class Utils
{
    /// <summary>
    /// One text file, <c>test.txt</c> with the content <c>Test</c>, in the default file's part.
    /// </summary>
    public static IFormFileCollection CreateTestFileCollection() =>
        CreateFiles((SecretFileParts.Default, "test.txt", "Test"));

    /// <summary>
    /// Text files, each in its own multipart part (e.g. <see cref="SecretFileParts.Default"/> or an environment's uid).
    /// </summary>
    public static IFormFileCollection CreateFiles(params (string Part, string FileName, string Content)[] files)
    {
        var collection = new FormFileCollection();
        foreach (var (part, fileName, content) in files)
        {
            var bytes = Encoding.UTF8.GetBytes(content);
            collection.Add(
                new FormFile(new MemoryStream(bytes), 0, bytes.Length, part, fileName)
                {
                    Headers = new HeaderDictionary { { "Content-Type", "text/plain" } },
                }
            );
        }

        return collection;
    }
}
