using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Text.Encodings.Web;
using Credible.Server.Extensions;
using Credible.Server.Features.Transport;
using Credible.Server.Infrastructure.OpenApi;
using Credible.Server.Infrastructure.Transport;
using Credible.Shared.Models;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Secrets;
using Credible.Shared.Transport;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenIddict.Validation.AspNetCore;

namespace Credible.Server.Tests.Infrastructure.Transport;

/// <summary>
/// The transport encryption through MVC, with the server's JSON settings, the session middleware, the filter and the
/// real handshake; the client is the CLI's (<see cref="TransportHandler"/>).
/// </summary>
public class TransportEncryptionTest
{
    // started by the tests that send requests
    private WebApplication? _app;
    private HttpClient _plain = null!;
    private HandshakeTransportSessionProvider _sessions = null!;
    private HttpClient _client = null!;

    [After(Test)]
    public async Task StopAsync()
    {
        if (_app == null)
        {
            return;
        }

        _client.Dispose();
        _plain.Dispose();
        _sessions.Dispose();
        await _app.DisposeAsync();
    }

    [Test]
    public async Task WithASession_SensitiveValues_TravelSealed()
    {
        await StartAsync(TransportEncryptionMode.Required);
        var session = (CryptoTransportSession)await _sessions.GetAsync();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/test/value");
        request.Headers.Add(TransportProtocol.SessionHeader, session.Ticket);
        using var raw = await _plain.SendAsync(request);
        var json = await raw.Content.ReadAsStringAsync();

        // only the value is sealed, the rest stays readable
        await Assert.That(json).DoesNotContain("s3cret").And.Contains("\"name\":\"Db\"").And.Contains("$sealed");

        // and the client opens it
        var opened = await _client.GetFromJsonAsync(
            "/api/test/value",
            GeneratedJsonContext.Default.GetSecretValueResponse
        );
        await Assert.That(opened!.Value).IsEqualTo("s3cret");
    }

    [Test]
    public async Task WithoutASession_Optional_SensitiveValuesArePlain()
    {
        await StartAsync(TransportEncryptionMode.Optional);

        var json = await _plain.GetStringAsync("/api/test/value");

        await Assert.That(json).Contains("\"value\":\"s3cret\"");
    }

    [Test]
    public async Task WithoutASession_Required_OnlySensitiveCallsAreRefused()
    {
        await StartAsync(TransportEncryptionMode.Required);

        using var value = await _plain.GetAsync("/api/test/value");
        using var file = await _plain.GetAsync("/api/test/file");
        using var create = await _plain.PostAsJsonAsync(
            "/api/test/secrets",
            new CreateSecretRequest(Guid.NewGuid(), "Db", "s3cret"),
            GeneratedJsonContext.Default.CreateSecretRequest
        );
        using var folders = await _plain.GetAsync("/api/test/folders");

        foreach (var refused in new[] { value, file, create })
        {
            await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
            await Assert
                .That(refused.Headers.GetValues(TransportProtocol.ErrorHeader).Single())
                .IsEqualTo(TransportProtocol.Errors.Required);
            await Assert.That(await refused.Content.ReadAsStringAsync()).DoesNotContain("s3cret");
        }

        await Assert.That(folders.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task SealedRequestValue_IsOpened()
    {
        await StartAsync(TransportEncryptionMode.Required);
        var session = (CryptoTransportSession)await _sessions.GetAsync();
        var sealedValue = TransportJson.CreateSealedValue(
            TransportCrypto.Seal(session.Key, "s3cret"u8, TransportDirection.Request)
        );

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/test/secrets")
        {
            Content = new StringContent(
                $$"""{"folderUid":"{{Guid.NewGuid()}}","name":"Db","value":{{sealedValue.ToJsonString()}}}""",
                Encoding.UTF8,
                "application/json"
            ),
        };
        request.Headers.Add(TransportProtocol.SessionHeader, session.Ticket);
        using var response = await _plain.SendAsync(request);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsEqualTo("received: s3cret");
    }

    [Test]
    public async Task SealedRequestValue_WithoutASession_IsABadRequest()
    {
        await StartAsync(TransportEncryptionMode.Optional);
        var session = (CryptoTransportSession)await _sessions.GetAsync();
        var sealedValue = TransportJson.CreateSealedValue(
            TransportCrypto.Seal(session.Key, "s3cret"u8, TransportDirection.Request)
        );

        using var response = await _plain.PostAsync(
            "/api/test/secrets",
            new StringContent(
                $$"""{"folderUid":"{{Guid.NewGuid()}}","name":"Db","value":{{sealedValue.ToJsonString()}}}""",
                Encoding.UTF8,
                "application/json"
            )
        );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task InvalidTicket_IsRefusedAsASessionError()
    {
        await StartAsync(TransportEncryptionMode.Required);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/test/folders");
        request.Headers.Add(TransportProtocol.SessionHeader, "not-a-ticket");
        using var response = await _plain.SendAsync(request);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(response.Headers.GetValues(TransportProtocol.ErrorHeader).Single())
            .IsEqualTo(TransportProtocol.Errors.Session);
    }

    [Test]
    public async Task File_IsSealed_AndOpenedByTheClient()
    {
        await StartAsync(TransportEncryptionMode.Required);
        var session = (CryptoTransportSession)await _sessions.GetAsync();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/test/file");
        request.Headers.Add(TransportProtocol.SessionHeader, session.Ticket);
        using var raw = await _plain.SendAsync(request);
        await Assert.That(raw.Content.Headers.ContentType!.MediaType).IsEqualTo(TransportProtocol.SealedContentType);
        await Assert.That(await raw.Content.ReadAsStringAsync()).DoesNotContain("-----BEGIN");

        using var opened = await _client.GetAsync("/api/test/file");
        await Assert.That(await opened.Content.ReadAsStringAsync()).IsEqualTo("-----BEGIN");
        await Assert.That(opened.Content.Headers.ContentType!.MediaType).IsEqualTo("application/x-pem-file");
    }

    [Test]
    public async Task SealedUpload_IsOpened()
    {
        await StartAsync(TransportEncryptionMode.Required);
        var session = (CryptoTransportSession)await _sessions.GetAsync();
        var sealedFile = TransportCrypto.Seal(
            session.Key,
            TransportProtocol.PackFile("application/x-pem-file", "-----BEGIN"u8),
            TransportDirection.Request
        );
        var file = new ByteArrayContent(sealedFile)
        {
            Headers = { ContentType = new MediaTypeHeaderValue(TransportProtocol.SealedContentType) },
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/test/upload")
        {
            Content = new MultipartFormDataContent { { file, "default", "cert.pem" } },
        };
        request.Headers.Add(TransportProtocol.SessionHeader, session.Ticket);
        using var response = await _plain.SendAsync(request);

        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo("cert.pem application/x-pem-file -----BEGIN");
    }

    [Test]
    public async Task SealedUpload_WithoutASession_IsABadRequest()
    {
        await StartAsync(TransportEncryptionMode.Optional);
        var file = new ByteArrayContent(new byte[40])
        {
            Headers = { ContentType = new MediaTypeHeaderValue(TransportProtocol.SealedContentType) },
        };

        using var response = await _plain.PostAsync(
            "/api/test/upload",
            new MultipartFormDataContent { { file, "default", "cert.pem" } }
        );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    [Arguments(TransportEncryptionMode.Optional)]
    [Arguments(TransportEncryptionMode.Required)]
    public async Task PlainRequestValue_WithASession_IsABadRequest(TransportEncryptionMode mode)
    {
        await StartAsync(mode);
        var session = await _sessions.GetAsync();

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/test/secrets")
        {
            Content = new StringContent(
                $$"""{"folderUid":"{{Guid.NewGuid()}}","name":"Db","value":"s3cret"}""",
                Encoding.UTF8,
                "application/json"
            ),
        };
        request.Headers.Add(TransportProtocol.SessionHeader, session.Ticket);
        using var response = await _plain.SendAsync(request);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await response.Content.ReadAsStringAsync()).DoesNotContain("received");
    }

    [Test]
    public async Task PlainUpload_WithASession_IsABadRequest()
    {
        await StartAsync(TransportEncryptionMode.Optional);
        var session = await _sessions.GetAsync();
        var file = new ByteArrayContent("-----BEGIN"u8.ToArray())
        {
            Headers = { ContentType = new MediaTypeHeaderValue("application/x-pem-file") },
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/test/upload")
        {
            Content = new MultipartFormDataContent { { file, "default", "cert.pem" } },
        };
        request.Headers.Add(TransportProtocol.SessionHeader, session.Ticket);
        using var response = await _plain.SendAsync(request);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    [Arguments("Development", TransportEncryptionMode.Optional)]
    [Arguments("Production", TransportEncryptionMode.Required)]
    [Arguments("Staging", TransportEncryptionMode.Required)]
    public async Task Mode_DependsOnTheEnvironment(string environment, TransportEncryptionMode expected)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSingleton<IHostEnvironment>(new TestHostEnvironment { EnvironmentName = environment });
        services.AddCredibleTransportEncryption();
        await using var provider = services.BuildServiceProvider();

        await Assert
            .That(provider.GetRequiredService<IOptions<TransportEncryptionOptions>>().Value.Mode)
            .IsEqualTo(expected);
    }

    [Test]
    [Arguments(typeof(Credible.Server.Features.Secrets.SecretsController), "GetSecretValueAsync", true)]
    [Arguments(typeof(Credible.Server.Features.Secrets.SecretsController), "GetSecretAsync", true)]
    [Arguments(typeof(Credible.Server.Features.Secrets.SecretsController), "GetFileAsync", true)]
    [Arguments(typeof(Credible.Server.Features.Secrets.SecretsController), "CreateAsync", true)]
    [Arguments(typeof(Credible.Server.Features.Secrets.SecretsController), "UpdateAsync", true)]
    [Arguments(typeof(Credible.Server.Features.Secrets.SecretsController), "GetVersionAsync", true)]
    [Arguments(typeof(Credible.Server.Features.Secrets.SecretsController), "ListSecretsAsync", false)]
    [Arguments(typeof(Credible.Server.Features.Secrets.SecretsController), "GetVersionsAsync", false)]
    [Arguments(typeof(Credible.Server.Features.Transforms.TransformsController), "ExecuteByPathAsync", true)]
    [Arguments(typeof(Credible.Server.Features.Transforms.TransformsController), "CreateAsync", false)]
    [Arguments(typeof(Credible.Server.Features.Clients.ClientsController), "RegenerateKeyAsync", true)]
    [Arguments(typeof(Credible.Server.Features.Clients.ClientsController), "AddKeyAsync", true)]
    [Arguments(typeof(Credible.Server.Features.Clients.ClientsController), "RemoveKeyAsync", false)]
    [Arguments(typeof(Credible.Server.Features.Clients.ClientsController), "CreateAsync", true)]
    [Arguments(typeof(Credible.Server.Features.Clients.ClientsController), "ListAsync", false)]
    [Arguments(typeof(Credible.Server.Features.Users.UsersController), "ResetPasswordAsync", true)]
    [Arguments(typeof(Credible.Server.Features.Settings.SettingsController), "UpdateRuntimeAsync", true)]
    [Arguments(typeof(Credible.Server.Features.Settings.SettingsController), "GetAsync", false)]
    [Arguments(typeof(Credible.Server.Features.Folders.FoldersController), "GetListAsync", false)]
    [Arguments(typeof(Credible.Server.Features.Folders.FoldersController), "GetItemsAsync", false)]
    public async Task SensitiveActions_AreFound(Type controller, string action, bool sensitive)
    {
        var method = controller.GetMethod(action, BindingFlags.Public | BindingFlags.Instance)
            ?? throw new InvalidOperationException($"{controller.Name}.{action} doesn't exist.");

        await Assert.That(SensitiveDataFilter.IsSensitive(method)).IsEqualTo(sensitive);
    }

    private async Task StartAsync(TransportEncryptionMode mode)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration[$"{TransportEncryptionOptions.Section}:Mode"] = mode.ToString();
        builder.Logging.ClearProviders();

        builder.Services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        builder.Services.AddCredibleTransportEncryption();
        builder.Services.AddScoped<CreateTransportSession.Handler>();
        builder.Services.AddScoped<CreateTransportSession.RequestValidator>();
        builder.Services.AddSingleton<UnhandledExceptionMiddleware>();
        // the API versions in the routes, as in the server
        builder.Services.AddCredibleOpenApi();

        // the API controllers' authentication and policy, which the handshake allows anonymously
        builder
            .Services.AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, NoAuthenticationHandler>(
                OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme,
                null
            );
        builder.Services.AddAuthorization(x =>
            x.AddPolicy(ServerGlobals.Policies.ApiScope, p => p.RequireAuthenticatedUser())
        );

        builder
            .Services.AddControllers()
            .AddCredibleApiJson()
            .ConfigureApplicationPartManager(x =>
            {
                x.ApplicationParts.Clear();
                x.ApplicationParts.Add(new AssemblyPart(typeof(TransportController).Assembly));
                x.ApplicationParts.Add(new AssemblyPart(typeof(TransportTestController).Assembly));
                x.FeatureProviders.Add(
                    new OnlyControllers(typeof(TransportController), typeof(TransportTestController))
                );
            });

        _app = builder.Build();
        _app.UseMiddleware<UnhandledExceptionMiddleware>();
        _app.UseMiddleware<TransportSessionMiddleware>();
        _app.UseRouting();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapControllers();
        await _app.StartAsync();

        var server = _app.GetTestServer();
        _plain = server.CreateClient();
        _sessions = new HandshakeTransportSessionProvider(server.CreateClient);
        _client = new HttpClient(new TransportHandler(_sessions) { InnerHandler = server.CreateHandler() })
        {
            BaseAddress = server.BaseAddress,
        };
    }

    private sealed class OnlyControllers(params Type[] controllers) : IApplicationFeatureProvider<ControllerFeature>
    {
        public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature)
        {
            feature.Controllers.Clear();
            foreach (var controller in controllers)
            {
                feature.Controllers.Add(controller.GetTypeInfo());
            }
        }
    }

    private sealed class NoAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder
    ) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
            Task.FromResult(AuthenticateResult.NoResult());
    }

    private sealed class TestHostEnvironment : IHostEnvironment
    {
        public string ApplicationName { get; set; } = "Credible";

        public IFileProvider ContentRootFileProvider { get; set; } = null!;

        public string ContentRootPath { get; set; } = "";

        public string EnvironmentName { get; set; } = "";
    }
}

/// <summary>
/// Actions with sensitive and other values, for <see cref="TransportEncryptionTest"/>.
/// </summary>
[ApiController]
[Route("api/test")]
public class TransportTestController : ControllerBase
{
    [HttpGet("value")]
    public GetSecretValueResponse Value() => new(Guid.NewGuid(), "Db", "s3cret");

    [HttpPost("secrets")]
    public string Create(CreateSecretRequest request) => $"received: {request.Value}";

    [HttpGet("folders")]
    public ListResponse<FolderListItem> Folders() => new(0, []);

    [SensitiveData]
    [HttpGet("file")]
    public FileResult File()
    {
        var content = "-----BEGIN"u8.ToArray();
        return TransportSessions.CurrentKey is { } key
            ? File(SealedFiles.Seal(key, "application/x-pem-file", content), TransportProtocol.SealedContentType)
            : File(content, "application/x-pem-file");
    }

    [HttpPost("upload")]
    public async Task<string> Upload()
    {
        var files = await SealedFiles.OpenAsync(Request.Form.Files, TransportSessions.CurrentKey);
        var file = files.Single();
        using var reader = new StreamReader(file.OpenReadStream());
        return $"{file.FileName} {file.ContentType} {await reader.ReadToEndAsync()}";
    }
}
