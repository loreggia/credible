# Token certificates

The server signs and encrypts the tokens it issues (for the admin UI and the CLI) with two certificates. By default it
generates them and stores them in the database, so they survive restarts and container updates and are shared by all
instances. A generated certificate is valid for a year; 30 days before it expires the server generates the next one,
which is used from the following day on, and keeps the old one until it expires, so issued tokens stay valid.

The private keys of the generated certificates are stored in the database, encrypted only if
[encryption](./encryption) is configured: otherwise anyone who can read the database can issue valid tokens.

## Your own certificates

You can also configure your own certificates instead, as PFX files or by thumbprint (see the
[settings](./configuration#authentication)). Each certificate needs an RSA key; create them e.g. with OpenSSL:

```sh
openssl req -x509 -newkey rsa:2048 -sha256 -nodes -days 3650 -subj "/CN=Credible Signing" \
  -addext "keyUsage=critical,digitalSignature" -keyout signing.key -out signing.crt
openssl pkcs12 -export -in signing.crt -inkey signing.key -out signing.pfx

openssl req -x509 -newkey rsa:2048 -sha256 -nodes -days 3650 -subj "/CN=Credible Encryption" \
  -addext "keyUsage=critical,keyEncipherment" -keyout encryption.key -out encryption.crt
openssl pkcs12 -export -in encryption.crt -inkey encryption.key -out encryption.pfx
```

```sh
Credible__Authentication__SigningCertificate__Path=/certs/signing.pfx
Credible__Authentication__SigningCertificate__Password=...
Credible__Authentication__EncryptionCertificate__Path=/certs/encryption.pfx
Credible__Authentication__EncryptionCertificate__Password=...
```

In the Docker image the server runs as the user `app` (UID 1654), which needs to be able to read the mounted files.
Keep the PFX files and their passwords secret: anyone with the signing certificate can issue valid tokens. Configured
certificates aren't rotated; replacing one invalidates the tokens issued with the old one.
