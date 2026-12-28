using System.Globalization;
using System.Security.Cryptography;
using Credible.Server.Infrastructure;
using Credible.Server.Infrastructure.Transport;
using Credible.Server.Resources;
using Credible.Shared.Models.Transport;
using Credible.Shared.Transport;
using FluentValidation;

namespace Credible.Server.Features.Transport;

/// <summary>
/// Starts a transport session (see <see cref="TransportProtocol"/>): an ECDH key agreement between the client's and an
/// ephemeral server key, whose session key goes back to the client in a ticket only the server can read.
/// </summary>
public static class CreateTransportSession
{
    public sealed class Handler : IRequestHandler<CreateTransportSessionRequest, CreateTransportSessionResponse>
    {
        private readonly TransportSessions _sessions;
        private readonly RequestValidator _validator;

        public Handler(TransportSessions sessions, RequestValidator validator)
        {
            _sessions = sessions;
            _validator = validator;
        }

        public async Task<CreateTransportSessionResponse> HandleAsync(
            CreateTransportSessionRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var clientPublicKey = Convert.FromBase64String(request.PublicKey);
            using var serverKey = TransportCrypto.CreateKeyPair();
            var serverPublicKey = TransportCrypto.ExportPublicKey(serverKey);

            byte[] key;
            try
            {
                key = TransportCrypto.DeriveSessionKey(serverKey, clientPublicKey, clientPublicKey, serverPublicKey);
            }
            catch (CryptographicException)
            {
                throw ApiException.BadRequest(ApiTexts.PublicKeyInvalid);
            }

            var (ticket, expiresAt) = _sessions.CreateTicket(key);
            return new CreateTransportSessionResponse(Convert.ToBase64String(serverPublicKey), ticket, expiresAt);
        }
    }

    public sealed class RequestValidator : AbstractValidator<CreateTransportSessionRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.PublicKey)
                .Must(IsPublicKey)
                .WithMessage(_ =>
                    string.Format(CultureInfo.CurrentCulture, ApiTexts.PublicKeyFormat, TransportProtocol.PublicKeySize)
                );
        }

        private static bool IsPublicKey(string value)
        {
            var bytes = new byte[TransportProtocol.PublicKeySize + 1];
            return Convert.TryFromBase64String(value, bytes, out var length)
                && length == TransportProtocol.PublicKeySize
                && bytes[0] == 0x04;
        }
    }
}
