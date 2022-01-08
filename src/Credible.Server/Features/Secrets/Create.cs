using System.Text;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Shared.Models.Secrets;
using MediatR;

namespace Credible.Server.Features.Secrets;

public static class Create
{
    public class Handler : IRequestHandler<CreateRequest, CreateResponse>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<CreateResponse> Handle(CreateRequest request, CancellationToken cancellationToken)
        {
            var secret = new Secret
            {
                Name = request.Name,
                Value = request.Value != null ? Encoding.UTF8.GetBytes(request.Value) : null
            };

            await _dbContext.Secrets.AddAsync(secret, cancellationToken);

            await _dbContext.SaveChangesAsync(cancellationToken);

            return new CreateResponse(secret.Uid, secret.Name);
        }
    }
}
