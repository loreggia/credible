using System.Collections.Immutable;
using Credible.Shared.Models.Authentication;

namespace Credible.Server.Models;

public class OneTimeToken
{
    public OneTimeToken(Guid identityUid, IdentityType identityType, IEnumerable<string>? scopes)
    {
        IdentityUid = identityUid;
        IdentityType = identityType;
        Scopes = scopes?.ToImmutableArray() ?? ImmutableArray<string>.Empty;
    }

    public IdentityType IdentityType { get; }
    public Guid IdentityUid { get; }
    public ImmutableArray<string> Scopes { get; }
}
