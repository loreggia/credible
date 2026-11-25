using System.Text;
using Microsoft.AspNetCore.Http;

namespace Credible.Server.Tests.Features;

public static class Utils
{
    public static IFormFileCollection CreateTestFileCollection()
    {
        var fileStream = new MemoryStream();
        fileStream.Write(Encoding.UTF8.GetBytes("Test"));
        fileStream.Position = 0;
        var formFile = new FormFile(fileStream, 0, fileStream.Length, "files", "test.txt")
        {
            Headers = new HeaderDictionary { { "Content-Type", "text/plain" } },
        };
        return new FormFileCollection { formFile };
    }
}
