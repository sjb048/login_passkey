import { useState } from 'react';
import {
  b64urlToBuffer,
  beginAuthentication,
  beginRegistration,
  completeAuthentication,
  completeRegistration,
} from '../services/authService';
import type { AuthTokenResponse } from '../types/auth';

export function usePasskey() {
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function register(username: string, email: string): Promise<AuthTokenResponse> {
    setLoading(true);
    setError(null);
    try {
      // Step 1: Ask backend for registration options
      const options = await beginRegistration(username, email);

      // Step 2: Ask the device (fingerprint sensor / FaceID / security key) to create a credential
      // The browser shows its own UI for this — you don't need to build a biometric UI
      const credential = await navigator.credentials.create({
        publicKey: {
          challenge: b64urlToBuffer(options.challenge),
          rp: { id: options.rpId, 
            name: options.rpName },
          user: {
            id: b64urlToBuffer(options.userId),
            name: options.userName,
            displayName: options.displayName,
          },
          pubKeyCredParams: [
            { type: 'public-key', alg: -7 },    // ES256 (ECDSA with P-256)
            { type: 'public-key', alg: -257 },   // RS256 (RSA) for broader compatibility
          ],
          excludeCredentials: options.excludeCredentials.map((c) => ({
            type: 'public-key' as PublicKeyCredentialType,
            id: b64urlToBuffer(c.id),
          })),
          authenticatorSelection: {
            residentKey: 'required',        // required for passkeys
            userVerification: 'required',   // require PIN or biometric
          },
          timeout: 60_000,      // 60 seconds for the user to touch the sensor
          attestation: 'none',  // don't verify device model — simplest option
        },
      }) as PublicKeyCredential | null;

      if (!credential) throw new Error('No credential returned.');

      // Step 3: Send the signed credential to the backend for verification
      return await completeRegistration(options, credential);
    } catch (err) {
      const msg = err instanceof Error ? err.message : 'Registration failed';
      setError(msg);
      throw err;
    } finally {
      setLoading(false);
    }
  }

  async function authenticate(username?: string): Promise<AuthTokenResponse> {
    setLoading(true);
    setError(null);
    try {
      // Step 1: Ask backend for assertion options (and the user's credential IDs)
      const options = await beginAuthentication(username);

      // Step 2: Ask the device to sign the challenge
      // If allowCredentials is empty, the browser shows a picker of ALL registered passkeys
      const credential = await navigator.credentials.get({
        publicKey: {
          challenge: b64urlToBuffer(options.challenge),
          rpId: options.rpId,
          allowCredentials: options.allowCredentials.map((c) => ({
            type: 'public-key' as PublicKeyCredentialType,
            id: b64urlToBuffer(c.id),
          })),
          userVerification: options.userVerification ?? 'required',
          timeout: 60_000,
        },
      }) as PublicKeyCredential | null;

      if (!credential) throw new Error('Authentication was cancelled.');

      // Step 3: Send the signed assertion to the backend
      return await completeAuthentication(options, credential);
    } catch (err) {
      const msg = err instanceof Error ? err.message : 'Authentication failed';
      setError(msg);
      throw err;
    } finally {
      setLoading(false);
    }
  }

  return { loading, error, register, authenticate };
}