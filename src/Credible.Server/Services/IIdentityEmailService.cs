using Credible.Server.DataAccess.Entities;

namespace Credible.Server.Services
{
    public interface IIdentityEmailService
    {
        Task SendEmailVerificationMessage(UserEntity user);
    }
}
