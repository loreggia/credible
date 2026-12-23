using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Audit;
using Credible.Shared.Models.Permissions;
using Microsoft.EntityFrameworkCore;
using OpenIddict.EntityFrameworkCore.Models;

namespace Credible.Server.Features.Audit;

/// <summary>
/// Lists the users and clients that have entries in the audit log, for its user filter: the server itself first, then
/// by name.
/// </summary>
public static class AuditUsers
{
    public sealed class Handler : IRequestHandler<List<AuditUser>>
    {
        private readonly IPermissionService _permissionService;
        private readonly ApplicationDbContext _dbContext;

        public Handler(IPermissionService permissionService, ApplicationDbContext dbContext)
        {
            _permissionService = permissionService;
            _dbContext = dbContext;
        }

        public async Task<List<AuditUser>> HandleAsync(CancellationToken cancellationToken)
        {
            await _permissionService.RequireAreaPermissionAsync(
                PermissionArea.Audit,
                PermissionLevel.Read,
                cancellationToken
            );

            // tokens are left out: they were recorded on every login
            var tokenTable = AuditModel.GetTable<OpenIddictEntityFrameworkCoreToken>(_dbContext.Model);
            var ids = await _dbContext
                .Audit.Where(a => a.Table != tokenTable)
                .Select(a => a.UserId)
                .Distinct()
                .ToListAsync(cancellationToken);
            var names = await AuditUserNames.GetNamesAsync(_dbContext, ids, cancellationToken);

            return ids.Select(id => new AuditUser(id, names.GetValueOrDefault(id, id)))
                .OrderBy(u => u.Id != AuditEntities.SystemUserId)
                .ThenBy(u => u.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }
}
