import React, { useEffect } from 'react';
import { BrowserRouter, Navigate, Route, Routes, useLocation } from 'react-router-dom';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { Toaster } from 'sonner';
import { AuthProvider, useAuth } from '@/context/AuthContext';
import { ConfirmProvider } from '@/context/ConfirmContext';
import { ThemeProvider, useTheme } from '@/context/ThemeContext';
import { AppShell } from '@/components/layout/AppShell';
import { LoginPage } from '@/pages/LoginPage';
import { ChangePasswordPage } from '@/pages/ChangePasswordPage';
import { OverviewPage } from '@/pages/OverviewPage';
import { TunnelsPage } from '@/pages/TunnelsPage';
import { ProvidersPage } from '@/pages/ProvidersPage';
import { CliPackagesPage } from '@/pages/CliPackagesPage';
import { RunsPage } from '@/pages/RunsPage';
import { SettingsPage } from '@/pages/SettingsPage';

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      retry: 1,
      refetchOnWindowFocus: false,
    },
  },
});

function ProtectedRoutes() {
  const { user, loading } = useAuth();
  if (loading) {
    return (
      <div className="min-h-screen flex items-center justify-center bg-canvas text-xs text-ink-muted">
        正在加载 FRPM 控制台...
      </div>
    );
  }
  if (!user) return <Navigate to="/login" replace />;
  if (user.mustChangePassword) return <Navigate to="/change-password" replace />;
  return <AppShell />;
}

function PasswordGate() {
  const { user, loading } = useAuth();
  if (loading) return null;
  if (!user) return <Navigate to="/login" replace />;
  return <ChangePasswordPage />;
}

function LoginGate() {
  const { user, loading } = useAuth();
  if (loading) return null;
  if (user) {
    return <Navigate to={user.mustChangePassword ? '/change-password' : '/'} replace />;
  }
  return <LoginPage />;
}

function ThemedToaster() {
  const { resolvedDark } = useTheme();
  return <Toaster richColors position="top-right" theme={resolvedDark ? 'dark' : 'light'} />;
}

const ROUTE_TITLES: Record<string, string> = {
  '/': '运行概览 - FRPM',
  '/tunnels': '隧道管理 - FRPM',
  '/providers': '供应商账号 - FRPM',
  '/cli': 'CLI 版本 - FRPM',
  '/runs': '运行日志 - FRPM',
  '/settings': '系统设置 - FRPM',
  '/login': '登录 - FRPM',
  '/change-password': '修改密码 - FRPM',
};

function RouteTitleUpdater() {
  const { pathname } = useLocation();
  useEffect(() => {
    document.title = ROUTE_TITLES[pathname] ?? 'FRPM · 内网穿透控制台';
  }, [pathname]);
  return null;
}

export function App() {
  return (
    <QueryClientProvider client={queryClient}>
      <ThemeProvider>
        <ConfirmProvider>
          <AuthProvider>
            <BrowserRouter>
              <RouteTitleUpdater />
              <Routes>
                <Route path="/login" element={<LoginGate />} />
                <Route path="/change-password" element={<PasswordGate />} />
                <Route element={<ProtectedRoutes />}>
                  <Route path="/" element={<OverviewPage />} />
                  <Route path="/tunnels" element={<TunnelsPage />} />
                  <Route path="/providers" element={<ProvidersPage />} />
                  <Route path="/cli" element={<CliPackagesPage />} />
                  <Route path="/runs" element={<RunsPage />} />
                  <Route path="/settings" element={<SettingsPage />} />
                </Route>
                <Route path="*" element={<Navigate to="/" replace />} />
              </Routes>
            </BrowserRouter>
            <ThemedToaster />
          </AuthProvider>
        </ConfirmProvider>
      </ThemeProvider>
    </QueryClientProvider>
  );
}
