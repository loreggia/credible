namespace Credible.Server.DataAccess;

public static class EntityExtensions
{
    public static string GetUidString(this IEntity entity)
    {
        return entity.Uid.ToString("D");
    }
}
