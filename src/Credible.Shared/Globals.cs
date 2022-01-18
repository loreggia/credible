namespace Credible.Shared;

public static class Globals
{
    public const string UiClientId = "Credible.UI";

    public static class ClaimTypes
    {
        public const string Id = "sub";
        public const string Uid = "uid";
    }

    public static class Roles
    {
        public const string Admin = "Admin";
    }

    public static class Scopes
    {
        public const string Admin = "admin";
        public const string Api = "api";
        public const string Roles = "roles";
    }
}
