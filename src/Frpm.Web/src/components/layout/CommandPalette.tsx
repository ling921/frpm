import React, { useEffect, useMemo, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Activity,
  Cloud,
  Copy,
  LayoutDashboard,
  Moon,
  Package,
  Play,
  RefreshCw,
  Search,
  Settings,
  Square,
  Sun,
  Terminal,
  Waypoints,
} from 'lucide-react';
import { toast } from 'sonner';
import { api } from '@/api/client';
import { useTheme } from '@/context/ThemeContext';
import { isTunnelRunning, providerLabel, tunnelPublicAddress } from '@/lib/format';

export function CommandPalette({ open, onClose }: { open: boolean; onClose: () => void }) {
  const [query, setQuery] = useState('');
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const { resolvedDark, toggleQuickTheme } = useTheme();

  const { data: tunnels = [] } = useQuery({
    queryKey: ['tunnels'],
    queryFn: api.tunnels.list,
    enabled: open,
  });

  useEffect(() => {
    if (!open) {
      setQuery('');
      return;
    }
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') onClose();
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [open, onClose]);

  const q = query.trim().toLowerCase();

  const navItems = useMemo(
    () =>
      [
        { label: '前往 概览', path: '/', icon: LayoutDashboard, keywords: 'overview dashboard 首页 概览' },
        { label: '前往 隧道管理', path: '/tunnels', icon: Waypoints, keywords: 'tunnels 隧道 代理' },
        { label: '前往 供应商账号', path: '/providers', icon: Cloud, keywords: 'providers 供应商 sakura lolia mefrp' },
        { label: '前往 CLI 版本', path: '/cli', icon: Package, keywords: 'cli frpc 版本 安装' },
        { label: '前往 运行日志', path: '/runs', icon: Terminal, keywords: 'runs logs 日志 终端' },
        { label: '前往 系统设置', path: '/settings', icon: Settings, keywords: 'settings 设置 主题 密码' },
      ].filter((item) => !q || item.label.toLowerCase().includes(q) || item.keywords.includes(q)),
    [q],
  );

  const matchedTunnels = useMemo(
    () =>
      tunnels
        .filter(
          (t) =>
            !t.isHidden &&
            (!q ||
              t.name.toLowerCase().includes(q) ||
              (t.remoteAddress || '').toLowerCase().includes(q) ||
              (t.providerAccountName || '').toLowerCase().includes(q)),
        )
        .slice(0, 6),
    [tunnels, q],
  );

  if (!open) return null;

  const runAndClose = (fn: () => void | Promise<void>) => {
    onClose();
    Promise.resolve(fn()).catch((err) => toast.error(err?.message || '操作失败'));
  };

  return (
    <div className="fixed inset-0 z-50 flex items-start justify-center pt-[14vh] px-4">
      <div className="fixed inset-0 bg-black/50 backdrop-blur-[2px]" onClick={onClose} />
      <div className="relative z-10 w-full max-w-xl bg-surface border border-line rounded-2xl shadow-2xl overflow-hidden">
        <div className="flex items-center gap-3 px-4 py-3 border-b border-line">
          <Search className="w-4 h-4 text-ink-muted shrink-0" />
          <input
            autoFocus
            value={query}
            onChange={(e) => setQuery(e.target.value)}
            placeholder="搜索隧道、页面或快捷命令..."
            className="w-full bg-transparent text-sm text-ink placeholder:text-ink-muted focus:outline-none"
          />
          <kbd className="text-[11px] font-mono px-1.5 py-0.5 rounded bg-subtle border border-line text-ink-muted">
            ESC
          </kbd>
        </div>

        <div className="max-h-[60vh] overflow-y-auto p-2 space-y-3">
          {matchedTunnels.length > 0 && (
            <div>
              <div className="px-2.5 py-1 text-[11px] font-medium text-ink-muted uppercase tracking-wider">
                隧道快捷操作
              </div>
              <div className="space-y-0.5">
                {matchedTunnels.map((tunnel) => {
                  const running = isTunnelRunning(tunnel.runtimeState);
                  const addr = tunnelPublicAddress(tunnel);
                  return (
                    <div
                      key={tunnel.id}
                      className="flex items-center justify-between gap-2 px-2.5 py-2 rounded-lg hover:bg-subtle transition-colors"
                    >
                      <button
                        type="button"
                        onClick={() => runAndClose(() => navigate('/tunnels'))}
                        className="flex items-center gap-2.5 min-w-0 flex-1 text-left cursor-pointer"
                      >
                        <Activity className={`w-4 h-4 shrink-0 ${running ? 'text-running' : 'text-ink-muted'}`} />
                        <div className="min-w-0">
                          <div className="text-sm font-medium text-ink truncate">{tunnel.name}</div>
                          <div className="text-xs text-ink-muted truncate">
                            {providerLabel(tunnel.providerType)} · {addr}
                          </div>
                        </div>
                      </button>
                      <div className="flex items-center gap-1 shrink-0">
                        {addr !== '—' && (
                          <button
                            type="button"
                            onClick={() =>
                              runAndClose(async () => {
                                await navigator.clipboard.writeText(addr);
                                toast.success('已复制访问地址');
                              })
                            }
                            className="p-1.5 rounded-md hover:bg-hover text-ink-secondary cursor-pointer"
                            title="复制地址"
                          >
                            <Copy className="w-3.5 h-3.5" />
                          </button>
                        )}
                        <button
                          type="button"
                          onClick={() =>
                            runAndClose(async () => {
                              if (running) {
                                await api.tunnels.stop(tunnel.id);
                                toast.success(`已停止 ${tunnel.name}`);
                              } else {
                                await api.tunnels.start(tunnel.id);
                                toast.success(`已启动 ${tunnel.name}`);
                              }
                              queryClient.invalidateQueries({ queryKey: ['tunnels'] });
                              queryClient.invalidateQueries({ queryKey: ['overview'] });
                            })
                          }
                          className="p-1.5 rounded-md hover:bg-hover text-ink-secondary cursor-pointer"
                          title={running ? '停止隧道' : '启动隧道'}
                        >
                          {running ? <Square className="w-3.5 h-3.5 text-danger" /> : <Play className="w-3.5 h-3.5 text-running" />}
                        </button>
                      </div>
                    </div>
                  );
                })}
              </div>
            </div>
          )}

          {navItems.length > 0 && (
            <div>
              <div className="px-2.5 py-1 text-[11px] font-medium text-ink-muted uppercase tracking-wider">
                页面导航
              </div>
              <div className="space-y-0.5">
                {navItems.map((item) => {
                  const Icon = item.icon;
                  return (
                    <button
                      key={item.path}
                      type="button"
                      onClick={() => runAndClose(() => navigate(item.path))}
                      className="w-full flex items-center gap-2.5 px-2.5 py-2 rounded-lg text-sm text-ink hover:bg-subtle transition-colors cursor-pointer"
                    >
                      <Icon className="w-4 h-4 text-ink-muted" />
                      <span>{item.label}</span>
                    </button>
                  );
                })}
              </div>
            </div>
          )}

          <div>
            <div className="px-2.5 py-1 text-[11px] font-medium text-ink-muted uppercase tracking-wider">
              全局动作
            </div>
            <div className="space-y-0.5">
              <button
                type="button"
                onClick={() =>
                  runAndClose(async () => {
                    await api.settings.syncNow();
                    toast.success('已触发供应商同步');
                    queryClient.invalidateQueries();
                  })
                }
                className="w-full flex items-center gap-2.5 px-2.5 py-2 rounded-lg text-sm text-ink hover:bg-subtle transition-colors cursor-pointer"
              >
                <RefreshCw className="w-4 h-4 text-ink-muted" />
                <span>立即同步全部供应商</span>
              </button>
              <button
                type="button"
                onClick={() => runAndClose(toggleQuickTheme)}
                className="w-full flex items-center gap-2.5 px-2.5 py-2 rounded-lg text-sm text-ink hover:bg-subtle transition-colors cursor-pointer"
              >
                {resolvedDark ? <Sun className="w-4 h-4 text-ink-muted" /> : <Moon className="w-4 h-4 text-ink-muted" />}
                <span>切换到{resolvedDark ? '浅色' : '深色'}模式</span>
              </button>
            </div>
          </div>
        </div>
      </div>
    </div>
  );
}
