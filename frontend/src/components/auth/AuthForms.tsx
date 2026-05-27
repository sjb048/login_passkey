import { useState, type FormEvent } from 'react';
import { usePasskey } from '../../hooks/usePasskey';
import { useAuth } from '../../context/AuthContext';

// ── Registration form ─────────────────────────────────────────────────────────
export function RegisterForm() {
  const [username, setUsername] = useState('');
  const [email, setEmail] = useState('');
  const { register, loading, error } = usePasskey();
  const { login } = useAuth();

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    const tokens = await register(username, email);
    // After successful registration, log the user in immediately
    login({ userId: tokens.userId, username: tokens.username, accessToken: tokens.accessToken });
  }

  return (
    <form onSubmit={handleSubmit}>
      <h2>Create account</h2>
      <label>Username
        <input type="text" value={username} onChange={e => setUsername(e.target.value)}
          required autoComplete="username" disabled={loading} />
      </label>
      <label>Email
        <input type="email" value={email} onChange={e => setEmail(e.target.value)}
          required autoComplete="email" disabled={loading} />
      </label>
      {error && <p style={{ color: 'red' }}>{error}</p>}
      <button type="submit" disabled={loading || !username || !email}>
        {loading ? 'Setting up passkey…' : 'Register with passkey 🔑'}
      </button>
    </form>
  );
}

// ── Login form ────────────────────────────────────────────────────────────────
export function LoginForm() {
  const [username, setUsername] = useState('');
  const { authenticate, loading, error } = usePasskey();
  const { login } = useAuth();

  // One-tap login — browser shows a picker of all your registered passkeys
  async function handlePasskeyLogin() {
    const tokens = await authenticate();  // no username = discoverable
    login({ userId: tokens.userId, username: tokens.username, accessToken: tokens.accessToken });
  }

  // Username-first login — useful if user has accounts on multiple sites
  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    const tokens = await authenticate(username);
    login({ userId: tokens.userId, username: tokens.username, accessToken: tokens.accessToken });
  }

  return (
    <div>
      <h2>Sign in</h2>
      {/* Discoverable: no username needed, browser shows a picker */}
      <button onClick={handlePasskeyLogin} disabled={loading}>
        {loading ? 'Waiting for device…' : '🔑 Sign in with passkey'}
      </button>

      <p>── or enter username ──</p>

      <form onSubmit={handleSubmit}>
        <input type="text" placeholder="Username" value={username}
          onChange={e => setUsername(e.target.value)}
          autoComplete="username webauthn"   /* "webauthn" triggers browser autofill */
          disabled={loading} />
        {error && <p style={{ color: 'red' }}>{error}</p>}
        <button type="submit" disabled={loading || !username}>Continue</button>
      </form>
    </div>
  );
}