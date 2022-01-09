global using System;
global using System.Collections.Generic;
global using System.ComponentModel.DataAnnotations;
global using Microsoft.AspNetCore;
global using Microsoft.AspNetCore.Mvc;

namespace Credible.Server;

public static class ServerGlobals
{
    public static class Policies
    {
        public const string AdminRole = "AdminRole";
        public const string AdminScope = "AdminScope";
        public const string ApiScope = "ApiScope";
    }

    public static class Roles
    {
        public const string Admin = "Admin";
    }
}
