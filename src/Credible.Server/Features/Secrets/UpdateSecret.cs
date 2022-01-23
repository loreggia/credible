using System.Text;
using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Secrets;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Secrets;

public static class UpdateSecret
{
    public sealed class Handler : IRequestHandler<UpdateSecretRequest>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<Unit> Handle(UpdateSecretRequest request, CancellationToken cancellationToken)
        {
            var secret = await _dbContext.Secrets.FirstOrDefaultAsync(s => s.Uid == request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            secret.Name = request.Name;

            if (request.Value != null)
            {
                secret.Value = Encoding.UTF8.GetBytes(request.Value);
            }

            await _dbContext.SaveChangesAsync(cancellationToken);

            return Unit.Value;
        }
    }
}
