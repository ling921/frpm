import React, { createContext, useContext, useEffect, useMemo, useState } from 'react';
import { api } from '@/api/client';
import type { UserPreferencesModel } from '@/api/types';

export const DEFAULT_PREFERENCES: UserPreferencesModel = {
  themeMode: 'auto',
  themeLightPrimaryColor: '#4f46e5',
  themeLightSecondaryColor: '#52606d',
  themeDarkPrimaryColor: '#6366f1',
  themeDarkSecondaryColor: '#a1a1aa',
};

interface ThemeContextValue {
  preferences: UserPreferencesModel;
  resolvedDark: boolean;
  applyPreferences: (prefs: UserPreferencesModel) => void;
  savePreferences: (prefs: UserPreferencesModel) => Promise<void>;
  toggleQuickTheme: () => void;
}

const ThemeContext = createContext<ThemeContextValue | null>(null);

export function ThemeProvider({ children }: { children: React.ReactNode }) {
  const [preferences, setPreferences] = useState<UserPreferencesModel>(() => {
    try {
      const cached = localStorage.getItem('frpm.theme');
      if (cached) return { ...DEFAULT_PREFERENCES, ...JSON.parse(cached) };
    } catch {
      // ignore storage errors
    }
    return DEFAULT_PREFERENCES;
  });

  const [systemDark, setSystemDark] = useState(() =>
    window.matchMedia('(prefers-color-scheme: dark)').matches,
  );

  useEffect(() => {
    const mq = window.matchMedia('(prefers-color-scheme: dark)');
    const handler = (e: MediaQueryListEvent) => setSystemDark(e.matches);
    mq.addEventListener('change', handler);
    return () => mq.removeEventListener('change', handler);
  }, []);

  const resolvedDark = useMemo(() => {
    if (preferences.themeMode === 'dark') return true;
    if (preferences.themeMode === 'light') return false;
    return systemDark;
  }, [preferences.themeMode, systemDark]);

  useEffect(() => {
    const root = document.documentElement;
    root.classList.toggle('dark', resolvedDark);
    const accent = resolvedDark
      ? preferences.themeDarkPrimaryColor || '#6366f1'
      : preferences.themeLightPrimaryColor || '#4f46e5';
    root.style.setProperty('--accent', accent);
    const themeColorMeta = document.querySelector('meta[name="theme-color"]');
    if (themeColorMeta) {
      themeColorMeta.setAttribute('content', resolvedDark ? '#09090b' : '#fafafa');
    }
    try {
      localStorage.setItem('frpm.theme', JSON.stringify(preferences));
    } catch {
      // ignore
    }
  }, [preferences, resolvedDark]);

  const applyPreferences = (prefs: UserPreferencesModel) => {
    setPreferences(prefs);
  };

  const savePreferences = async (prefs: UserPreferencesModel) => {
    setPreferences(prefs);
    const saved = await api.preferences.save(prefs);
    setPreferences(saved);
  };

  const toggleQuickTheme = () => {
    const nextMode = resolvedDark ? 'light' : 'dark';
    const next = { ...preferences, themeMode: nextMode };
    setPreferences(next);
    api.preferences.save(next).catch(() => {});
  };

  return (
    <ThemeContext.Provider
      value={{ preferences, resolvedDark, applyPreferences, savePreferences, toggleQuickTheme }}
    >
      {children}
    </ThemeContext.Provider>
  );
}

export function useTheme() {
  const ctx = useContext(ThemeContext);
  if (!ctx) throw new Error('useTheme must be used inside ThemeProvider');
  return ctx;
}
