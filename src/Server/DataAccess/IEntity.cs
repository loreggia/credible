using Credible.Server.Infrastructure;

namespace Credible.Server.DataAccess;

public interface IEntity : IIdentifiable
{
    DateTimeOffset Created { get; set; }

    string Creator { get; set; }

    long Id { get; set; }

    DateTimeOffset Modified { get; set; }

    string Modifier { get; set; }
}
