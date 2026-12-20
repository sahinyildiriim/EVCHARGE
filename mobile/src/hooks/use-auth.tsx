import { createContext, use, useEffect, useState, type ReactNode } from 'react';

import {
  currentRefreshToken,
  del,
  endSession,
  post,
  put,
  restoreSession,
  setSessionEndedHandler,
  startSession,
} from '@/lib/api/client';
import type { AuthResponse, UserProfile } from '@/lib/api/types';

type AuthStatus = 'loading' | 'signedOut' | 'signedIn';

export type RegisterInput = { fullName: string; email: string; password: string };
export type ProfileInput = { fullName: string; email: string; phone: string | null };

type AuthContextValue = {
  status: AuthStatus;
  user: UserProfile | null;
  login: (email: string, password: string) => Promise<void>;
  register: (input: RegisterInput) => Promise<void>;
  logout: () => Promise<void>;
  updateProfile: (input: ProfileInput) => Promise<void>;
  changePassword: (currentPassword: string, newPassword: string) => Promise<void>;
  deleteAccount: (password: string) => Promise<void>;
  forgotPassword: (email: string) => Promise<void>;
  resetPassword: (email: string, code: string, newPassword: string) => Promise<void>;
};

const AuthContext = createContext<AuthContextValue | null>(null);

/** Who is signed in. Restores the saved session on start and signs out when it expires. */
export function AuthProvider({ children }: { children: ReactNode }) {
  const [status, setStatus] = useState<AuthStatus>('loading');
  const [user, setUser] = useState<UserProfile | null>(null);

  useEffect(() => {
    let active = true;
    restoreSession()
      .then((auth) => {
        if (!active) return;
        setUser(auth?.user ?? null);
        setStatus(auth ? 'signedIn' : 'signedOut');
      })
      .catch(() => active && setStatus('signedOut'));

    setSessionEndedHandler(() => {
      setUser(null);
      setStatus('signedOut');
    });
    return () => {
      active = false;
      setSessionEndedHandler(null);
    };
  }, []);

  const signIn = async (auth: AuthResponse) => {
    await startSession(auth);
    setUser(auth.user);
    setStatus('signedIn');
  };

  const signOutLocally = async () => {
    await endSession();
    setUser(null);
    setStatus('signedOut');
  };

  const value: AuthContextValue = {
    status,
    user,
    login: async (email, password) =>
      signIn(
        await post<AuthResponse>(
          '/api/auth/login',
          { email: email.trim(), password },
          { auth: false },
        ),
      ),
    register: async ({ fullName, email, password }) =>
      signIn(
        await post<AuthResponse>(
          '/api/auth/register',
          { fullName: fullName.trim(), email: email.trim(), password, acceptTerms: true },
          { auth: false },
        ),
      ),
    logout: async () => {
      const refreshToken = currentRefreshToken();
      // Signing out works offline too; revoking the token on the server is best effort.
      if (refreshToken) post('/api/auth/logout', { refreshToken }, { auth: false }).catch(() => {});
      await signOutLocally();
    },
    updateProfile: async (input) => setUser(await put<UserProfile>('/api/me', input)),
    changePassword: async (currentPassword, newPassword) =>
      signIn(await post<AuthResponse>('/api/me/password', { currentPassword, newPassword })),
    deleteAccount: async (password) => {
      await del('/api/me', { password });
      await signOutLocally();
    },
    forgotPassword: async (email) =>
      post('/api/auth/forgot-password', { email: email.trim() }, { auth: false }),
    resetPassword: async (email, code, newPassword) =>
      post(
        '/api/auth/reset-password',
        { email: email.trim(), token: code.trim(), newPassword },
        { auth: false },
      ),
  };

  return <AuthContext value={value}>{children}</AuthContext>;
}

export function useAuth() {
  const context = use(AuthContext);
  if (!context) throw new Error('useAuth must be used inside AuthProvider');
  return context;
}

const NO_USER: UserProfile = {
  id: '',
  fullName: '',
  email: '',
  phone: null,
  roles: [],
  operatorId: null,
};

/**
 * The signed-in user, for screens behind the sign-in guard. While such a screen is leaving
 * after a sign-out it gets an empty profile instead of crashing.
 */
export function useUser() {
  return useAuth().user ?? NO_USER;
}
