# Clients

A client is the identity of a pipeline or a service: the CLI authenticates as one with its client ID and private key,
and reads what the client's [folder permissions](./folders-and-permissions) allow. Developers sign in as themselves
instead, with [`credible login`](../cli/authentication#signing-in-as-yourself).

## Keys

Clients authenticate with a key pair instead of a secret (`private_key_jwt`, RFC 7523): for each token request the CLI
signs a short-lived client assertion (2 minutes, single use) with the client's private key, and the server only knows
the public key. The server refuses an assertion that was already used, or that is valid for longer than 10 minutes, so a
logged assertion is useless once it's used or expired. Client secrets aren't supported.

- **Creating a client** in the admin UI generates a key pair by default and shows the private key once; store it, e.g.
  as a pipeline secret. To keep the private key out of Credible altogether, create the key pair where the client runs
  and paste its public key (PEM or JWK) instead:

  ```sh
  openssl ecparam -name prime256v1 -genkey -noout | openssl pkcs8 -topk8 -nocrypt -out client-key.pem
  openssl pkey -in client-key.pem -pubout
  ```

- Keys are ECDSA P-256 (ES256) or RSA with at least 2048 bits (RS256), unencrypted PEM (PKCS#8, SEC 1 or PKCS#1).
- The CLI's `--client-key` / `Credible__Authentication__ClientKey` takes the PEM text or the path of a PEM file (see
  [Authentication](../cli/authentication#in-pipelines)).
- **Rotating without downtime:** add a new key under "Manage keys", move the client to it, then remove the old key.
  **Regenerate key** replaces all keys with a new one at once, like a password reset: the old keys stop working right
  away.

::: warning Write on Clients means access to every client's secrets
Whoever can add a key to a client can authenticate as it, and the client's own keys keep working, so nothing breaks to
give it away. Adding a key is recorded in the audit log; give Write on Clients only to the people who may act as any
pipeline.
:::
