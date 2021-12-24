global using System;
global using System.Collections.Generic;
global using System.ComponentModel.DataAnnotations;

namespace Credible.Server;

public static class ServerGlobals
{
    public static class Policies
    {
        public const string AdminScope = "AdminScope";
        public const string ApiScope = "ApiScope";
    }
}
