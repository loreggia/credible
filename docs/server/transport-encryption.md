# Transport encryption

Behind a reverse proxy that terminates TLS, anything that logs or inspects request and response bodies (debug logging,
a WAF, an APM agent) would see the secrets. So the sensitive values travel encrypted between the CLI or the admin UI and
the server itself: secret values and files (also their versions), transform output, generated client private keys
and passwords, and the SendGrid API key. Everything else stays readable JSON.

The client starts a session with an ephemeral key exchange (ECDH P-256) and gets a session ticket that only the server
can read (protected by ASP.NET Core data protection, like the login cookies); it sends the ticket with every API call.
The sensitive values are then sealed with AES-256-GCM, in JSON as `{"$sealed": "..."}`. There's no key to configure.

- `Credible:TransportEncryption:Mode` is `Required` by default (`Optional` in the Development environment): API calls
  without a session that would send or receive sensitive values are refused with a `400` (other calls, e.g. listing
  folders, still work with curl). `Optional` also serves them unencrypted. With a session, sensitive values must be
  encrypted in either mode.
- The API docs (`/docs/`) are only available in the Development environment.
- Not covered: headers (e.g. the bearer token, a file's name in `Content-Disposition`), URLs and the sign-in endpoints
  (`/connect/*`); TLS still protects them up to the proxy.

::: warning
The credentials aren't covered either: the access and refresh tokens, and the password of the admin UI's login.
Someone who can read them in the proxy's logs can sign in and start their own session, so keep `/connect/*` and
`/Identity/*` bodies and the `Authorization` header out of the proxy's logs. The CLI doesn't send a secret: its client
assertion is only valid for a few minutes and only once (see [Clients](../concepts/clients)).
:::
