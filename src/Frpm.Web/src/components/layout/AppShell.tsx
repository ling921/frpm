import React, { useEffect, useState } from 'react';
import { NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom';
import {
  Cloud,
  LayoutDashboard,
  LogOut,
  Menu,
  Moon,
  Package,
  PanelLeftClose,
  PanelLeftOpen,
  Search,
  Settings,
  Sun,
  Terminal,
  Waypoints,
  X,
} from 'lucide-react';
import { useAuth } from '@/context/AuthContext';
import { useTheme } from '@/context/ThemeContext';
import { cn } from '@/lib/format';
import { CommandPalette } from './CommandPalette';
import { SiteFooter } from './SiteFooter';

const NAV_ITEMS = [
  { to: '/', label: '概览', icon: LayoutDashboard, end: true },
  { to: '/tunnels', label: '隧道', icon: Waypoints },
  { to: '/providers', label: '供应商', icon: Cloud },
  { to: '/cli', label: 'CLI 管理', icon: Package },
  { to: '/runs', label: '运行日志', icon: Terminal },
  { to: '/settings', label: '设置', icon: Settings },
];

export function AppShell() {
  const [collapsed, setCollapsed] = useState(false);
  const [mobileOpen, setMobileOpen] = useState(false);
  const [paletteOpen, setPaletteOpen] = useState(false);
  const { user, logout } = useAuth();
  const { resolvedDark, toggleQuickTheme } = useTheme();
  const navigate = useNavigate();
  const { pathname } = useLocation();
  const isWorkbenchPage = pathname === '/runs' || pathname === '/tunnels';

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') {
        e.preventDefault();
        setPaletteOpen((v) => !v);
      }
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, []);

  const handleLogout = async () => {
    await logout();
    navigate('/login', { replace: true });
  };

  const renderNav = (compact: boolean) => (
    <div className="flex flex-col h-full">
      <div className={cn('h-14 flex items-center border-b border-line px-3.5', compact ? 'justify-center' : 'justify-between')}>
        <div className="flex items-center gap-2.5 min-w-0">
          <img src="/frpm-mark.svg" alt="FRPM" className="w-7 h-7 rounded-lg shrink-0 shadow-xs" />
          {!compact && (
            <div className="min-w-0">
              <div className="text-sm font-semibold tracking-tight text-ink leading-none">FRPM</div>
              <div className="text-[11px] text-ink-muted mt-0.5 truncate">内网穿透控制台</div>
            </div>
          )}
        </div>
        {!compact && (
          <button
            type="button"
            onClick={() => setCollapsed(true)}
            className="hidden lg:inline-flex p-1.5 rounded-md text-ink-muted hover:text-ink hover:bg-subtle cursor-pointer"
            title="收起侧边栏"
          >
            <PanelLeftClose className="w-4 h-4" />
          </button>
        )}
      </div>

      {!compact ? (
        <div className="px-3 pt-3 pb-1">
          <button
            type="button"
            onClick={() => setPaletteOpen(true)}
            className="w-full h-8 px-2.5 rounded-lg bg-subtle/80 hover:bg-subtle border border-line flex items-center justify-between text-xs text-ink-muted transition-colors cursor-pointer"
          >
            <span className="flex items-center gap-2">
              <Search className="w-3.5 h-3.5" />
              <span>搜索或命令...</span>
            </span>
            <kbd className="text-[10px] font-mono px-1.5 py-0.5 rounded bg-surface border border-line text-ink-muted">
              Ctrl K
            </kbd>
          </button>
        </div>
      ) : (
        <div className="px-2 pt-3 pb-1 flex flex-col items-center gap-1">
          <button
            type="button"
            onClick={() => setCollapsed(false)}
            className="p-2 rounded-lg text-ink-muted hover:text-ink hover:bg-subtle cursor-pointer"
            title="展开侧边栏"
          >
            <PanelLeftOpen className="w-4 h-4" />
          </button>
          <button
            type="button"
            onClick={() => setPaletteOpen(true)}
            className="p-2 rounded-lg text-ink-muted hover:text-ink hover:bg-subtle cursor-pointer"
            title="命令面板 (Ctrl+K)"
          >
            <Search className="w-4 h-4" />
          </button>
        </div>
      )}

      <nav className="flex-1 px-2.5 py-2 space-y-0.5 overflow-y-auto">
        {NAV_ITEMS.map((item) => {
          const Icon = item.icon;
          return (
            <NavLink
              key={item.to}
              to={item.to}
              end={item.end}
              onClick={() => setMobileOpen(false)}
              title={compact ? item.label : undefined}
              className={({ isActive }) =>
                cn(
                  'flex items-center gap-2.5 rounded-lg text-sm transition-colors',
                  compact ? 'justify-center h-9 w-9 mx-auto' : 'px-2.5 h-9',
                  isActive
                    ? 'bg-accent/10 text-accent font-medium'
                    : 'text-ink-secondary hover:text-ink hover:bg-subtle',
                )
              }
            >
              <Icon className="w-4 h-4 shrink-0" />
              {!compact && <span className="truncate">{item.label}</span>}
            </NavLink>
          );
        })}
      </nav>

      <div className="p-2.5 border-t border-line space-y-1">
        <button
          type="button"
          onClick={toggleQuickTheme}
          title={resolvedDark ? '切换浅色模式' : '切换深色模式'}
          className={cn(
            'flex items-center gap-2.5 rounded-lg text-xs text-ink-secondary hover:text-ink hover:bg-subtle transition-colors cursor-pointer w-full',
            compact ? 'justify-center h-9' : 'px-2.5 h-8',
          )}
        >
          {resolvedDark ? <Sun className="w-4 h-4 shrink-0" /> : <Moon className="w-4 h-4 shrink-0" />}
          {!compact && <span>{resolvedDark ? '浅色外观' : '深色外观'}</span>}
        </button>

        <div
          className={cn(
            'flex items-center rounded-lg',
            compact ? 'justify-center py-1' : 'justify-between px-2.5 py-1.5 bg-subtle/60 border border-line/60',
          )}
        >
          {!compact && (
            <div className="min-w-0">
              <div className="text-xs font-medium text-ink truncate">{user?.userName || 'admin'}</div>
              <div className="text-[11px] text-ink-muted">管理员</div>
            </div>
          )}
          <button
            type="button"
            onClick={handleLogout}
            className="p-1.5 rounded-md text-ink-muted hover:text-danger hover:bg-danger/10 transition-colors cursor-pointer"
            title="退出登录"
          >
            <LogOut className="w-3.5 h-3.5" />
          </button>
        </div>
      </div>
    </div>
  );

  return (
    <div
      className={cn(
        'flex bg-canvas text-ink',
        isWorkbenchPage ? 'min-h-screen lg:h-screen lg:overflow-hidden' : 'min-h-screen',
      )}
    >
      {/* Desktop sidebar */}
      <aside
        className={cn(
          'hidden lg:block shrink-0 bg-surface border-r border-line sticky top-0 h-screen transition-all duration-150',
          collapsed ? 'w-16' : 'w-56',
        )}
      >
        {renderNav(collapsed)}
      </aside>

      {/* Mobile drawer */}
      {mobileOpen && (
        <div className="fixed inset-0 z-50 lg:hidden flex">
          <div className="fixed inset-0 bg-black/50" onClick={() => setMobileOpen(false)} />
          <aside className="relative z-10 w-60 bg-surface border-r border-line h-full">
            <button
              type="button"
              onClick={() => setMobileOpen(false)}
              className="absolute top-3.5 right-3 p-1.5 rounded-md text-ink-muted hover:text-ink"
            >
              <X className="w-4 h-4" />
            </button>
            {renderNav(false)}
          </aside>
        </div>
      )}

      {/* Main area */}
      <div className="flex-1 min-w-0 min-h-0 flex flex-col">
        <header className="lg:hidden h-14 px-4 bg-surface border-b border-line flex items-center justify-between sticky top-0 z-30">
          <button
            type="button"
            onClick={() => setMobileOpen(true)}
            className="p-2 -ml-2 rounded-lg text-ink-secondary hover:bg-subtle cursor-pointer"
            aria-label="打开导航菜单"
          >
            <Menu className="w-5 h-5" />
          </button>
          <div className="flex items-center gap-2">
            <img src="/frpm-mark.svg" alt="FRPM" className="w-6 h-6 rounded-md shadow-2xs" />
            <span className="text-sm font-semibold tracking-tight">FRPM</span>
          </div>
          <div className="flex items-center gap-1 -mr-1">
            <button
              type="button"
              onClick={toggleQuickTheme}
              className="p-2 rounded-lg text-ink-secondary hover:bg-subtle cursor-pointer"
              aria-label="切换浅/深色主题"
            >
              {resolvedDark ? <Sun className="w-4 h-4" /> : <Moon className="w-4 h-4" />}
            </button>
            <button
              type="button"
              onClick={() => setPaletteOpen(true)}
              className="p-2 rounded-lg text-ink-secondary hover:bg-subtle cursor-pointer"
              aria-label="打开搜索与命令面板"
            >
              <Search className="w-4 h-4" />
            </button>
          </div>
        </header>

        <main className="flex-1 min-h-0 w-full max-w-[1440px] mx-auto px-4 sm:px-6 lg:px-8 pt-6 pb-4 flex flex-col">
          <div className="flex-1 min-h-0 flex flex-col">
            <Outlet />
          </div>
          <SiteFooter />
        </main>
      </div>

      <CommandPalette open={paletteOpen} onClose={() => setPaletteOpen(false)} />
    </div>
  );
}
