import { AuthProvider, useAuth } from './context/AuthContext';
import { LoginForm } from './components/auth/AuthForms';
import { RegisterForm } from './components/auth/AuthForms';
import { useState } from 'react';

function AppContent() {
  const { user, logout, isAuthenticated } = useAuth();
  const [showRegister, setShowRegister] = useState(false);

  if (isAuthenticated) {
    return (
      <div>
        <h1>Welcome, {user!.username}!</h1>
        <p>You are logged in with a passkey.</p>
        <button onClick={logout}>Sign out</button>
      </div>
    );
  }

  return (
    <div>
      {showRegister ? <RegisterForm /> : <LoginForm />}
      <button onClick={() => setShowRegister(s => !s)}>
        {showRegister ? 'Already have an account? Sign in' : "Don't have an account? Register"}
      </button>
    </div>
  );
}

export default function App() {
  return (
    <AuthProvider>
      <AppContent />
    </AuthProvider>
  );
}