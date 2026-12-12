# Encryption

Configure a key-encryption key (KEK) so that the sensitive data in the database is encrypted: the secret values and
files (with their versions), the SendGrid API key, the private keys of the generated
[token certificates](./token-certificates) and the data protection keys. Without one it's stored unencrypted, readable
by anyone with access to the database or a backup of it, and the server logs a warning on startup.

The KEK is kept outside the database: either a random 256-bit key or a certificate with an RSA key (a PFX file or a
certificate in the certificate store, configured like the [token certificates](./token-certificates)):

```sh
# a key, e.g. from a secret store
Credible__Encryption__Key=$(openssl rand -base64 32)

# or a certificate
Credible__Encryption__Certificate__Path=/certs/encryption-key.pfx
Credible__Encryption__Certificate__Password=...
```

The values are encrypted with AES-256-GCM by data keys that are stored in the database, wrapped by the KEK.

## Adding a KEK later

You can start without a KEK, e.g. to try Credible out, and configure one later: on the next start the data stored so
far is encrypted. The unencrypted data protection keys are replaced, so everyone has to sign in again and the links in
password reset and confirmation mails sent before stop working. The data stored before stays readable in the backups
taken until then, and possibly in the database files (e.g. SQLite keeps deleted pages until `VACUUM`): if those may
have leaked, change the secrets themselves.

::: danger Keep the KEK safe and backed up
Without it the encrypted data can't be read: once the database holds encrypted data, the server refuses to start
without the KEK (or with a different one). Encryption can't be turned off again once data is encrypted.
:::

## Rotating the KEK

Configure the new key or certificate as the current one and the old one as `PreviousKey` or `PreviousCertificate`
(either kind, e.g. to switch from a key to a certificate), then restart. On startup everything the old KEK wraps is
wrapped with the new one; the values themselves don't change. The server then logs that the previous KEK isn't used
anymore: once all instances run with the new configuration, remove it. Rotate again only after that.
