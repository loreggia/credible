using System.Linq.Expressions;
using System.Text.Json;
using Credible.Server.Infrastructure;
using Credible.Shared;
using Credible.Shared.Authentication;
using Credible.Shared.Models.Clients;
using FluentValidation;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;

namespace Credible.Server.Features.Clients;

/// <summary>
/// Reads and changes the public keys clients authenticate with (<c>private_key_jwt</c>). The keys are the
/// application's JSON Web Key Set, which OpenIddict checks client assertions against; when each key was added is kept
/// in the application's properties.
/// </summary>
public static class ClientKeys
{
    /// <summary>
    /// The application property with the dates the keys were added, by key ID.
    /// </summary>
    public const string AddedAtProperty = "credible_key_added_at";

    /// <summary>
    /// The server's own clients (the admin UI and the CLI's <c>credible login</c>), which it registers on startup: they
    /// aren't managed on the clients page, so they can't be changed or deleted there.
    /// </summary>
    public static readonly string[] OwnClientIds = [SharedGlobals.UiClientId, SharedGlobals.CliClientId];

    /// <summary>
    /// Whether an application is managed on the clients page: not one of the <see cref="OwnClientIds"/>.
    /// </summary>
    public static readonly Expression<Func<OpenIddictEntityFrameworkCoreApplication, bool>> IsManaged = app =>
        !OwnClientIds.Contains(app.ClientId);

    /// <summary>
    /// Finds a client that is managed on the clients page, i.e. not one of the server's own clients (<see cref="IsManaged"/>).
    /// </summary>
    /// <param name="manager">The application manager.</param>
    /// <param name="clientId">The client ID.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <exception cref="ApiException">There's no such client.</exception>
    public static async Task<object> FindClientAsync(
        IOpenIddictApplicationManager manager,
        string clientId,
        CancellationToken cancellationToken
    )
    {
        if (OwnClientIds.Contains(clientId))
        {
            throw ApiException.NotFound();
        }

        return await manager.FindByClientIdAsync(clientId, cancellationToken) ?? throw ApiException.NotFound();
    }

    /// <summary>
    /// Creates the key for a request: the given public key, or a new key pair when there's none.
    /// </summary>
    /// <param name="publicKey">The public key as PEM or JWK, or null to generate a key pair.</param>
    /// <returns>The key; it has the private key when it was generated.</returns>
    /// <exception cref="ApiException">The public key isn't valid (the validators check this first).</exception>
    public static ClientKey CreateKey(string? publicKey)
    {
        if (string.IsNullOrWhiteSpace(publicKey))
        {
            return ClientKey.Generate();
        }

        try
        {
            return ImportPublicKey(publicKey);
        }
        catch (FormatException ex)
        {
            throw ApiException.BadRequest(ex.Message);
        }
    }

    /// <summary>
    /// Saves a changed application, refusing the change when someone else changed the application meanwhile.
    /// </summary>
    /// <param name="manager">The application manager.</param>
    /// <param name="application">The application.</param>
    /// <param name="descriptor">The changed descriptor.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <exception cref="ApiException">The application was changed meanwhile.</exception>
    public static async Task UpdateAsync(
        IOpenIddictApplicationManager manager,
        object application,
        OpenIddictApplicationDescriptor descriptor,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await manager.UpdateAsync(application, descriptor, cancellationToken);
        }
        catch (OpenIddictExceptions.ConcurrencyException)
        {
            throw ApiException.Conflict("The client was changed meanwhile; reload it and try again.");
        }
    }

    /// <summary>
    /// Adds a key to a descriptor's key set.
    /// </summary>
    /// <param name="descriptor">The application's descriptor.</param>
    /// <param name="key">The key.</param>
    /// <param name="addedAt">When the key is added.</param>
    /// <returns>The added key's info.</returns>
    /// <exception cref="ApiException">The client already has the key.</exception>
    public static ClientKeyInfo AddKey(
        OpenIddictApplicationDescriptor descriptor,
        ClientKey key,
        DateTimeOffset addedAt
    )
    {
        descriptor.JsonWebKeySet ??= new JsonWebKeySet();
        if (descriptor.JsonWebKeySet.Keys.Any(k => k.Kid == key.Thumbprint))
        {
            throw ApiException.Conflict("The client already has this key.");
        }

        descriptor.JsonWebKeySet.Keys.Add(key.ToPublicJsonWebKey());

        var dates = ReadAddedAt(descriptor.Properties);
        dates[key.Thumbprint] = addedAt;
        WriteAddedAt(descriptor, dates);

        return new ClientKeyInfo(key.Thumbprint, key.Algorithm, addedAt);
    }

    /// <summary>
    /// Removes a key from a descriptor's key set.
    /// </summary>
    /// <param name="descriptor">The application's descriptor.</param>
    /// <param name="keyId">The key's ID.</param>
    /// <exception cref="ApiException">There's no such key, or it's the client's last one.</exception>
    public static void RemoveKey(OpenIddictApplicationDescriptor descriptor, string keyId)
    {
        var keys = descriptor.JsonWebKeySet?.Keys ?? [];
        var key = keys.FirstOrDefault(k => k.Kid == keyId) ?? throw ApiException.NotFound("The key doesn't exist.");

        if (keys.Count == 1)
        {
            throw ApiException.Conflict(
                "A client's last key can't be removed; add another key first, or regenerate the key."
            );
        }

        keys.Remove(key);

        var dates = ReadAddedAt(descriptor.Properties);
        dates.Remove(keyId);
        WriteAddedAt(descriptor, dates);
    }

    /// <summary>
    /// Removes all keys from a descriptor's key set.
    /// </summary>
    /// <param name="descriptor">The application's descriptor.</param>
    public static void ClearKeys(OpenIddictApplicationDescriptor descriptor)
    {
        descriptor.JsonWebKeySet = new JsonWebKeySet();
        descriptor.Properties.Remove(AddedAtProperty);
    }

    /// <summary>
    /// Lists an application's keys.
    /// </summary>
    /// <param name="manager">The application manager.</param>
    /// <param name="application">The application.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    public static async Task<IReadOnlyList<ClientKeyInfo>> GetKeysAsync(
        IOpenIddictApplicationManager manager,
        object application,
        CancellationToken cancellationToken
    )
    {
        var set = await manager.GetJsonWebKeySetAsync(application, cancellationToken);
        if (set == null || set.Keys.Count == 0)
        {
            return [];
        }

        var properties = await manager.GetPropertiesAsync(application, cancellationToken);
        var dates = ReadAddedAt(properties);

        return set
            .Keys.Select(k => new ClientKeyInfo(
                k.Kid,
                k.Alg,
                k.Kid != null && dates.TryGetValue(k.Kid, out var addedAt) ? addedAt : null
            ))
            .OrderBy(k => k.AddedAt)
            .ToList();
    }

    /// <summary>
    /// Adds the validation of an optional public key (PEM or JWK, no private key) to a rule.
    /// </summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <param name="rule">The rule for the public key.</param>
    public static IRuleBuilderOptionsConditions<T, string?> ValidPublicKey<T>(this IRuleBuilder<T, string?> rule)
    {
        return rule.Custom(
            (value, context) =>
            {
                if (string.IsNullOrWhiteSpace(value))
                {
                    return;
                }

                try
                {
                    using var key = ImportPublicKey(value);
                }
                catch (FormatException ex)
                {
                    context.AddFailure(ex.Message);
                }
            }
        );
    }

    private const string PrivateKeyMessage =
        "This is a private key: paste the public key only, and keep the private key where the client runs.";

    private static ClientKey ImportPublicKey(string text)
    {
        // ClientKey refuses RSA private JWKs with a message about the format; here the point is that it's private
        if (IsPrivateJsonWebKey(text))
        {
            throw new FormatException(PrivateKeyMessage);
        }

        var key = ClientKey.Import(text);
        if (key.HasPrivateKey)
        {
            key.Dispose();
            throw new FormatException(PrivateKeyMessage);
        }

        return key;
    }

    private static bool IsPrivateJsonWebKey(string text)
    {
        if (!text.TrimStart().StartsWith('{'))
        {
            return false;
        }

        try
        {
            return !string.IsNullOrEmpty(JsonWebKey.Create(text).D);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static Dictionary<string, DateTimeOffset> ReadAddedAt(IReadOnlyDictionary<string, JsonElement> properties)
    {
        if (
            properties.TryGetValue(AddedAtProperty, out var element)
            && element.ValueKind == JsonValueKind.Object
            && element.Deserialize<Dictionary<string, DateTimeOffset>>() is { } dates
        )
        {
            return dates;
        }

        return [];
    }

    private static void WriteAddedAt(
        OpenIddictApplicationDescriptor descriptor,
        Dictionary<string, DateTimeOffset> dates
    )
    {
        descriptor.Properties[AddedAtProperty] = JsonSerializer.SerializeToElement(dates);
    }
}
