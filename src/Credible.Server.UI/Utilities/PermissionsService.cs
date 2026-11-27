using System.Net.Http.Json;
using Credible.Shared.Models;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;

namespace Credible.Server.UI.Utilities;

/// <summary>
/// Loads the signed-in user's permissions from the server.
/// </summary>
public interface IPermissionsService
{
    /// <summary>
    /// Gets the signed-in user's permissions: loaded once, and again after a failed load.
    /// </summary>
    Task<UserPermissions> GetAsync();
}

public sealed class PermissionsService : IPermissionsService
{
    private readonly HttpClient _httpClient;
    private Task<UserPermissions>? _loading;

    public PermissionsService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<UserPermissions> GetAsync()
    {
        _loading ??= LoadAsync();
        var permissions = await _loading;
        if (ReferenceEquals(permissions, UserPermissions.None))
        {
            // try again next time, e.g. after signing in
            _loading = null;
        }

        return permissions;
    }

    private async Task<UserPermissions> LoadAsync()
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync(
                "Account/Permissions",
                GeneratedJsonContext.Default.AccountPermissionsResponse
            );
            return response != null ? UserPermissions.From(response) : UserPermissions.None;
        }
        catch (AccessTokenNotAvailableException)
        {
            return UserPermissions.None;
        }
        catch (HttpRequestException)
        {
            return UserPermissions.None;
        }
    }
}
