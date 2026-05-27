// Mirrors RegistrationOptionsResult from the backend
export interface RegistrationOptionsResponse {
  challengeId: string;
  challenge: string;      // base64url random bytes from server
  rpId: string;           // e.g. "localhost"
  rpName: string;         // e.g. "My Passkey App"
  userId: string;         // base64url user handle
  username: string;
  displayName: string;
  excludeCredentials: { id: string; type: string }[];
}

// Mirrors AssertionOptionsResult from the backend
export interface AssertionOptionsResponse {
  challengeId: string;
  challenge: string;
  rpId: string;
  allowCredentials: { id: string; type: string }[];
  userVerification: UserVerificationRequirement;
}

// Mirrors AuthTokenResult from the backend
export interface AuthTokenResponse {
  accessToken: string;
  refreshToken: string;
  username: string;
  userId: string;
}

// Local state — what we store after a successful login
export interface AuthUser {
  userId: string;
  username: string;
  accessToken: string;
}