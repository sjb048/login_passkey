import { useState, type FormEvent } from 'react';
import { usePasskey } from '../../hooks/usePasskey';
import { useAuth } from '../../context/AuthContext';

export function AuthPage() {
  const [mode, setMode] = useState<'login' | 'register'>('login');

  return (
    <div className="min-h-screen bg-zinc-950 text-white flex items-center justify-center p-6">
      <div className="w-full max-w-md bg-zinc-900 border border-zinc-800 rounded-2xl shadow-2xl p-8">
        
        {/* Header */}
        <div className="text-center mb-8">
          <div className="text-5xl mb-4">🔐</div>
          <h1 className="text-3xl font-bold">
            Passkey Auth
          </h1>
          <p className="text-zinc-400 mt-2">
            Secure passwordless authentication
          </p>
        </div>

        {/* Tabs */}
        <div className="flex bg-zinc-800 rounded-xl p-1 mb-8">
          <button
            onClick={() => setMode('login')}
            className={`flex-1 py-2 rounded-lg transition ${
              mode === 'login'
                ? 'bg-white text-black font-semibold'
                : 'text-zinc-400'
            }`}
          >
            Sign in
          </button>

          <button
            onClick={() => setMode('register')}
            className={`flex-1 py-2 rounded-lg transition ${
              mode === 'register'
                ? 'bg-white text-black font-semibold'
                : 'text-zinc-400'
            }`}
          >
            Register
          </button>
        </div>

        {mode === 'login' ? <LoginForm /> : <RegisterForm />}
      </div>
    </div>
  );
}

// ─────────────────────────────────────────────────────────────
// Register
// ─────────────────────────────────────────────────────────────

function RegisterForm() {
  const [username, setUsername] = useState('');
  const [email, setEmail] = useState('');

  const { register, loading, error } = usePasskey();
  const { login } = useAuth();

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();

    try {
      const tokens = await register(username, email);

      login({
        userId: tokens.userId,
        username: tokens.username,
        accessToken: tokens.accessToken,
      });
    } catch {
      // handled by hook
    }
  }

  return (
    <form onSubmit={handleSubmit} className="space-y-5">

      <div>
        <label className="block text-sm text-zinc-400 mb-2">
          Username
        </label>

        <input
          type="text"
          value={username}
          onChange={(e) => setUsername(e.target.value)}
          autoComplete="username"
          disabled={loading}
          className="w-full rounded-xl bg-zinc-800 border border-zinc-700 px-4 py-3 outline-none focus:ring-2 focus:ring-white"
          placeholder="alice"
        />
      </div>

      <div>
        <label className="block text-sm text-zinc-400 mb-2">
          Email
        </label>

        <input
          type="email"
          value={email}
          onChange={(e) => setEmail(e.target.value)}
          autoComplete="email"
          disabled={loading}
          className="w-full rounded-xl bg-zinc-800 border border-zinc-700 px-4 py-3 outline-none focus:ring-2 focus:ring-white"
          placeholder="alice@example.com"
        />
      </div>

      {error && (
        <div className="bg-red-500/10 border border-red-500/30 text-red-400 rounded-xl p-3 text-sm">
          {error}
        </div>
      )}

      <button
        type="submit"
        disabled={loading || !username || !email}
        className="w-full rounded-xl bg-white text-black py-3 font-semibold hover:opacity-90 transition disabled:opacity-50"
      >
        {loading ? 'Creating passkey...' : 'Create passkey'}
      </button>

      <p className="text-xs text-zinc-500 text-center">
        Uses Face ID, Touch ID, Windows Hello, or security keys
      </p>
    </form>
  );
}

// ─────────────────────────────────────────────────────────────
// Login
// ─────────────────────────────────────────────────────────────

function LoginForm() {
  const [username, setUsername] = useState('');

  const { authenticate, loading, error } = usePasskey();
  const { login } = useAuth();

  async function handlePasskeyLogin() {
    try {
      const tokens = await authenticate();

      login({
        userId: tokens.userId,
        username: tokens.username,
        accessToken: tokens.accessToken,
      });
    } catch {
      // handled in hook
    }
  }

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();

    try {
      const tokens = await authenticate(username);

      login({
        userId: tokens.userId,
        username: tokens.username,
        accessToken: tokens.accessToken,
      });
    } catch {
      // handled in hook
    }
  }

  return (
    <div className="space-y-6">

      {/* One-tap login */}
      <button
        onClick={handlePasskeyLogin}
        disabled={loading}
        className="w-full rounded-2xl bg-white text-black py-4 font-semibold text-lg hover:opacity-90 transition disabled:opacity-50"
      >
        {loading ? 'Waiting for device...' : '🔑 Continue with passkey'}
      </button>

      <div className="flex items-center gap-3">
        <div className="h-px bg-zinc-800 flex-1" />
        <span className="text-zinc-500 text-sm">or</span>
        <div className="h-px bg-zinc-800 flex-1" />
      </div>

      {/* Username login */}
      <form onSubmit={handleSubmit} className="space-y-4">

        <div>
          <label className="block text-sm text-zinc-400 mb-2">
            Username
          </label>

          <input
            type="text"
            placeholder="alice"
            value={username}
            onChange={(e) => setUsername(e.target.value)}
            autoComplete="username webauthn"
            disabled={loading}
            className="w-full rounded-xl bg-zinc-800 border border-zinc-700 px-4 py-3 outline-none focus:ring-2 focus:ring-white"
          />
        </div>

        {error && (
          <div className="bg-red-500/10 border border-red-500/30 text-red-400 rounded-xl p-3 text-sm">
            {error}
          </div>
        )}

        <button
          type="submit"
          disabled={loading || !username}
          className="w-full rounded-xl border border-zinc-700 py-3 hover:bg-zinc-800 transition disabled:opacity-50"
        >
          Continue with username
        </button>
      </form>
    </div>
  );
}