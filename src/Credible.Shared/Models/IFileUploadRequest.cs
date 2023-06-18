using Microsoft.AspNetCore.Http;

namespace Credible.Shared.Models;

public interface IFileUploadRequest
{
    IFormFileCollection? Files { get; set; }
}
