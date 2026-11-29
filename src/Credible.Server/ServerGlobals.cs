global using System;
global using System.Collections.Generic;
global using System.ComponentModel.DataAnnotations;
global using Microsoft.AspNetCore;
global using Microsoft.AspNetCore.Mvc;

namespace Credible.Server;

public static class ServerGlobals
{
    /// <summary>
    /// Response headers of the API.
    /// </summary>
    public static class Headers
    {
        /// <summary>
        /// When the secret value expires, as an ISO 8601 date and time.
        /// </summary>
        public const string ExpiresAt = "X-Credible-Expires-At";

        /// <summary>
        /// Whether the secret value has expired: <c>true</c> or <c>false</c>.
        /// </summary>
        public const string Expired = "X-Credible-Expired";
    }

    public static class Policies
    {
        public const string AdminRole = "AdminRole";
        public const string AdminScope = "AdminScope";
        public const string ApiScope = "ApiScope";
    }
}
