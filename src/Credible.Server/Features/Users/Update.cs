using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Users;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Users;

public static class Update
{
    public sealed class Handler : IRequestHandler<UpdateRequest>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<Unit> Handle(UpdateRequest request, CancellationToken cancellationToken)
        {
            var entity = await _dbContext.Users.FirstOrDefaultAsync(s => s.Uid == request.Uid, cancellationToken)
                         ?? throw ApiException.NotFound();

            entity.UserName = request.Name;

            await _dbContext.SaveChangesAsync(cancellationToken);

            return Unit.Value;
        }
    }
}
