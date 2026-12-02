// The admin UI's side of the transport encryption of sensitive values (Credible.Shared.Transport.TransportProtocol):
// .NET in the browser has neither ECDH nor AES-GCM, so the keys live here, in WebCrypto, and can't be exported.

const keyPairs = new Map<string, CryptoKeyPair>();
const sessionKeys = new Map<string, CryptoKey>();

// the standard AES-GCM nonce (TransportProtocol.NonceSize)
const nonceSize = 12;

/**
 * Creates an ephemeral P-256 key pair for a handshake.
 * @returns The pair's id and its public key, an uncompressed point.
 */
export async function createKeyPair(): Promise<{ id: string; publicKey: Uint8Array<ArrayBuffer> }> {
  const keyPair = await crypto.subtle.generateKey({ name: "ECDH", namedCurve: "P-256" }, false, ["deriveBits"]);
  const id = crypto.randomUUID();
  keyPairs.set(id, keyPair);
  const publicKey = new Uint8Array(await crypto.subtle.exportKey("raw", keyPair.publicKey));
  return { id, publicKey };
}

/**
 * Derives the session key from the server's public key: HKDF-SHA256 over the ECDH secret, with both public keys as
 * salt. The key pair is discarded; the session key gets its id.
 * @param id The key pair's id.
 * @param clientPublicKey The client's public key.
 * @param serverPublicKey The server's public key.
 * @param info The HKDF info (TransportProtocol.KeyInfo).
 */
export async function deriveSession(
  id: string,
  clientPublicKey: Uint8Array<ArrayBuffer>,
  serverPublicKey: Uint8Array<ArrayBuffer>,
  info: Uint8Array<ArrayBuffer>,
) {
  const keyPair = keyPairs.get(id);
  if (!keyPair) {
    throw new Error("Unknown key pair.");
  }

  keyPairs.delete(id);
  const serverKey = await crypto.subtle.importKey(
    "raw",
    serverPublicKey,
    { name: "ECDH", namedCurve: "P-256" },
    false,
    [],
  );
  const secret = await crypto.subtle.deriveBits({ name: "ECDH", public: serverKey }, keyPair.privateKey, 256);
  const hkdfKey = await crypto.subtle.importKey("raw", secret, "HKDF", false, ["deriveKey"]);

  const salt = new Uint8Array(clientPublicKey.length + serverPublicKey.length);
  salt.set(clientPublicKey);
  salt.set(serverPublicKey, clientPublicKey.length);

  const sessionKey = await crypto.subtle.deriveKey(
    { name: "HKDF", hash: "SHA-256", salt, info },
    hkdfKey,
    { name: "AES-GCM", length: 256 },
    false,
    ["encrypt", "decrypt"],
  );
  sessionKeys.set(id, sessionKey);
}

/**
 * Forgets a key pair or a session key, e.g. after a failed handshake or when the session was renewed.
 * @param id The key pair's or session's id.
 */
export function forget(id: string) {
  keyPairs.delete(id);
  sessionKeys.delete(id);
}

/**
 * Seals a value: nonce | ciphertext | tag.
 * @param id The session's id.
 * @param associatedData The associated data.
 * @param plaintext The value.
 */
export async function seal(
  id: string,
  associatedData: Uint8Array<ArrayBuffer>,
  plaintext: Uint8Array<ArrayBuffer>,
): Promise<Uint8Array<ArrayBuffer>> {
  const nonce = crypto.getRandomValues(new Uint8Array(nonceSize));
  const ciphertext = new Uint8Array(
    await crypto.subtle.encrypt({ name: "AES-GCM", iv: nonce, additionalData: associatedData }, getKey(id), plaintext),
  );
  const sealed = new Uint8Array(nonceSize + ciphertext.length);
  sealed.set(nonce);
  sealed.set(ciphertext, nonceSize);
  return sealed;
}

/**
 * Opens a sealed value.
 * @param id The session's id.
 * @param associatedData The associated data.
 * @param sealed The sealed value.
 */
export async function open(
  id: string,
  associatedData: Uint8Array<ArrayBuffer>,
  sealed: Uint8Array<ArrayBuffer>,
): Promise<Uint8Array<ArrayBuffer>> {
  return new Uint8Array(
    await crypto.subtle.decrypt(
      { name: "AES-GCM", iv: sealed.subarray(0, nonceSize), additionalData: associatedData },
      getKey(id),
      sealed.subarray(nonceSize),
    ),
  );
}

function getKey(id: string): CryptoKey {
  const key = sessionKeys.get(id);
  if (!key) {
    throw new Error("Unknown transport session.");
  }

  return key;
}
