using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;

namespace Credible.Server.Tests
{
    public class TestUrlHelper : IUrlHelper
    {
        public ActionContext ActionContext => new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor());

        public string? Action(UrlActionContext actionContext)
        {
            return string.Empty;
        }

        public string? Content(string? contentPath)
        {
            return string.Empty;
        }

        public bool IsLocalUrl(string? url)
        {
            return true;
        }

        public string? Link(string? routeName, object? values)
        {
            return string.Empty;
        }

        public string? RouteUrl(UrlRouteContext routeContext)
        {
            return string.Empty;
        }
    }
}
