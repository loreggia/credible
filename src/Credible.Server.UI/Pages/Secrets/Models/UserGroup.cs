namespace Credible.Server.UI.Pages.Secrets.Models;

public class UserGroup
{
    public UserGroup(Guid uid, string name)
    {
        Uid = uid;
        Name = name;
    }

    public string Name { get; set; }
    public Guid Uid { get; set; }
}
