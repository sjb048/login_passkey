import type {
  AssertionOptionsResponse,
  AuthTokenResponse,
  RegistrationOptionsResponse,
} from '../types/auth';

// const API = import.meta.env.VITE_API_BASE_URL ?? 'https://localhost:7001/api';
const API = import.meta.env.VITE_API_BASE_URL ?? 'http://localhost:5029/api';

// ── base64url ↔ ArrayBuffer helpers ──────────────────────────────────────────
// Used everywhere — defined once here (DRY)

export const b64urlToBuffer = (b64url: string): ArrayBuffer => {
  // base64url → base64 → binary → ArrayBuffer
  const b64 = b64url.replace(/-/g, '+').replace(/_/g, '/');
  const bin = atob(b64);
  return Uint8Array.from(bin, (c) => c.charCodeAt(0)).buffer;
};

export const bufferToB64url = (buf: ArrayBuffer): string => {
  // ArrayBuffer → binary → base64 → base64url
  const bytes = new Uint8Array(buf);
  let bin = '';
  bytes.forEach((b) => (bin += String.fromCharCode(b)));
  return btoa(bin).replace(/\+/g, '-').replace(/\//g, '_').replace(/=/g, '');
};

// ── Registration API calls ────────────────────────────────────────────────────

export async function beginRegistration(
  username: string,
  email: string
): Promise<RegistrationOptionsResponse> {
  const res = await fetch(`${API}/auth/attestation/options`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ username, email }),
  });
  if (!res.ok) throw new Error(await res.text());
  return res.json();
}

export async function completeRegistration(
  options: RegistrationOptionsResponse,
  credential: PublicKeyCredential  // returned by navigator.credentials.create()
): Promise<AuthTokenResponse> {
  
  const response = credential.response as AuthenticatorAttestationResponse;
  const res = await fetch(`${API}/auth/attestation/result`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({
      challengeId: options.challengeId,
      rawId: bufferToB64url(credential.rawId),
      clientDataJSON: bufferToB64url(response.clientDataJSON),
      attestationObject: bufferToB64url(response.attestationObject),
    }),
  });
  if (!res.ok) throw new Error(await res.text());
  return res.json();
}

// ── Authentication API calls ──────────────────────────────────────────────────

export async function beginAuthentication(
  username?: string
): Promise<AssertionOptionsResponse> {
  const res = await fetch(`${API}/auth/assertion/options`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ username: username ?? null }),
  });
  if (!res.ok) throw new Error(await res.text());
  return res.json();
}

export async function completeAuthentication(
  options: AssertionOptionsResponse,
  credential: PublicKeyCredential  // returned by navigator.credentials.get()
): Promise<AuthTokenResponse> {
  const response = credential.response as AuthenticatorAssertionResponse;
  const res = await fetch(`${API}/auth/assertion/result`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({
      challengeId: options.challengeId,
      rawId: bufferToB64url(credential.rawId),
      clientDataJSON: bufferToB64url(response.clientDataJSON),
      authenticatorData: bufferToB64url(response.authenticatorData),
      signature: bufferToB64url(response.signature),
      userHandle: response.userHandle ? bufferToB64url(response.userHandle) : null,
    }),
  });
  if (!res.ok) throw new Error(await res.text());
  return res.json();
}