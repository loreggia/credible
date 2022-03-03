using MediatR;
using Microsoft.AspNetCore.Http;

namespace Credible.Shared.Models
{
    public interface IFileUploadRequest<out TResponse> : IRequest<TResponse>
    {
        IFormFileCollection? Files { get; set; }
    }
}
