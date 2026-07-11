using Microsoft.AspNetCore.Http;

namespace Credible.Server.Tests;

public class TestHttpContextAccessor : IHttpContextAccessor
{
    public TestHttpContextAccessor()
    {
        HttpContext = new DefaultHttpContext();
    }

    public HttpContext? HttpContext { get; set; }
}
