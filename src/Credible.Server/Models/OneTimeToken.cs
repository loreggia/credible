namespace Credible.Server.Models;

public class OneTimeToken
{
    public OneTimeToken(Guid userUid, IEnumerable<string>? scopes)
    {
        UserUid = userUid;
        Scopes = scopes?.ToArray() ?? Array.Empty<string>();
    }

    public IReadOnlyCollection<string> Scopes { get; }
    public Guid UserUid { get; }
}
