import React, { createContext, useCallback, useContext, useEffect, useState } from 'react';
import { api } from '@/api/client';
import type { AuthUser } from '@/api/types';
import { useTheme } from './ThemeContext';

interface AuthContextValue {
  user: AuthUser | null;
  loading: boolean;
  refresh: () => Promise<void>;
  login: (userName: string, password: string, rememberMe?: boolean) => Promise<AuthUser>;
  logout: () => Promise<void>;
  setUser: (user: AuthUser | null) => void;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: React.ReactNode }) {
  const [user, setUser] = useState<AuthUser | null>(null);
  const [loading, setLoading] = useState(true);
  const { applyPreferences } = useTheme();

  const loadPreferences = useCallback(async () => {
    try {
      const prefs = await api.preferences.get();
      applyPreferences(prefs);
    } catch {
      // ignore if forced password change or offline
    }
  }, [applyPreferences]);

  const refresh = useCallback(async () => {
    try {
      const me = await api.auth.me();
      setUser(me);
      if (!me.mustChangePassword) {
        await loadPreferences();
      }
    } catch {
      setUser(null);
    } finally {
      setLoading(false);
    }
  }, [loadPreferences]);

  useEffect(() => {
    refresh();
  }, [refresh]);

  const login = async (userName: string, password: string, rememberMe = true) => {
    const me = await api.auth.login(userName, password, rememberMe);
    setUser(me);
    if (!me.mustChangePassword) {
      await loadPreferences();
    }
    return me;
  };

  const logout = async () => {
    await api.auth.logout();
    setUser(null);
  };

  return (
    <AuthContext.Provider value={{ user, loading, refresh, login, logout, setUser }}>
      {children}
    </AuthContext.Provider>
  );
}

export function useAuth() {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used inside AuthProvider');
  return ctx;
}
