using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Shared.Models.UserGroups;
using MediatR;

namespace Credible.Server.Features.UserGroups;

public static class Create
{
    public sealed class Handler : IRequestHandler<CreateRequest, CreateResponse>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<CreateResponse> Handle(CreateRequest request, CancellationToken cancellationToken)
        {
            var entity = new UserGroup
            {
                Name = request.Name
            };

            await _dbContext.UserGroups.AddAsync(entity, cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);

            return new CreateResponse(entity.Uid, entity.Name);
        }
    }
}
