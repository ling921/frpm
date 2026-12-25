import React, { useEffect, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  KeyRound,
  Palette,
  RefreshCw,
  Save,
  Server,
  Shield,
} from 'lucide-react';
import { toast } from 'sonner';
import { api } from '@/api/client';
import { useTheme } from '@/context/ThemeContext';
import { useAuth } from '@/context/AuthContext';
import { Button, Card, Field, Input } from '@/components/ui/primitives';
import { formatDateTime, formatUptime } from '@/lib/format';

const ACCENT_PRESETS = [
  { name: '靛蓝 Indigo', light: '#4f46e5', dark: '#6366f1' },
  { name: '天蓝 Blue', light: '#2563eb', dark: '#3b82f6' },
  { name: '翡翠 Emerald', light: '#059669', dark: '#10b981' },
  { name: '紫罗兰 Violet', light: '#7c3aed', dark: '#8b5cf6' },
  { name: '玫瑰 Rose', light: '#e11d48', dark: '#f43f5e' },
  { name: '琥珀 Amber', light: '#d97706', dark: '#f59e0b' },
];

export function SettingsPage() {
  const [tab, setTab] = useState<'appearance' | 'system' | 'security'>('appearance');
  const queryClient = useQueryClient();
  const { preferences, savePreferences } = useTheme();
  const { setUser } = useAuth();

  // Appearance local form
  const [themeMode, setThemeMode] = useState(preferences.themeMode);
  const [lightPrimary, setLightPrimary] = useState(preferences.themeLightPrimaryColor);
  const [darkPrimary, setDarkPrimary] = useState(preferences.themeDarkPrimaryColor);
  const [savingTheme, setSavingTheme] = useState(false);

  // System settings
  const { data: settings } = useQuery({
    queryKey: ['settings'],
    queryFn: api.settings.get,
  });
  const [syncInterval, setSyncInterval] = useState('60');

  useEffect(() => {
    if (settings) setSyncInterval(String(settings.providerSyncIntervalSeconds));
  }, [settings]);

  // Security form
  const [currentPassword, setCurrentPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');

  const handleSaveTheme = async () => {
    setSavingTheme(true);
    try {
      await savePreferences({
        ...preferences,
        themeMode,
        themeLightPrimaryColor: lightPrimary,
        themeDarkPrimaryColor: darkPrimary,
      });
      toast.success('外观偏好已保存');
    } catch (err: any) {
      toast.error(err?.message || '保存外观失败');
    } finally {
      setSavingTheme(false);
    }
  };

  const saveSystemMutation = useMutation({
    mutationFn: () => api.settings.save(Number(syncInterval)),
    onSuccess: () => {
      toast.success('系统同步配置已更新');
      queryClient.invalidateQueries({ queryKey: ['settings'] });
    },
    onError: (e: any) => toast.error(e?.message || '保存失败'),
  });

  const syncNowMutation = useMutation({
    mutationFn: api.settings.syncNow,
    onSuccess: () => {
      toast.success('已触发立即同步');
      queryClient.invalidateQueries({ queryKey: ['settings'] });
    },
    onError: (e: any) => toast.error(e?.message || '触发同步失败'),
  });

  const changePasswordMutation = useMutation({
    mutationFn: async () => {
      if (newPassword.length < 8) throw new Error('新密码长度至少为 8 位');
      if (newPassword !== confirmPassword) throw new Error('两次输入的新密码不一致');
      return api.auth.changePassword(currentPassword, newPassword);
    },
    onSuccess: (updated) => {
      setUser(updated);
      setCurrentPassword('');
      setNewPassword('');
      setConfirmPassword('');
      toast.success('管理员密码已修改');
    },
    onError: (e: any) => toast.error(e?.message || '修改密码失败'),
  });

  return (
    <div className="flex-1 flex flex-col gap-6 max-w-4xl w-full">
      <div>
        <h1 className="text-xl font-semibold tracking-tight text-ink">系统设置</h1>
        <p className="text-xs text-ink-muted mt-0.5">自定义外观配色、后台同步策略与管理员安全</p>
      </div>

      <div className="flex items-center gap-1 p-1 rounded-xl bg-subtle border border-line w-fit">
        {[
          { id: 'appearance', label: '外观偏好', icon: Palette },
          { id: 'system', label: '同步与环境', icon: Server },
          { id: 'security', label: '账号安全', icon: Shield },
        ].map((item) => {
          const Icon = item.icon;
          return (
            <button
              key={item.id}
              type="button"
              onClick={() => setTab(item.id as any)}
              className={`inline-flex items-center gap-2 px-3 py-1.5 rounded-lg text-xs font-medium transition-colors cursor-pointer ${
                tab === item.id ? 'bg-surface text-ink shadow-2xs' : 'text-ink-muted hover:text-ink'
              }`}
            >
              <Icon className="w-3.5 h-3.5" />
              <span>{item.label}</span>
            </button>
          );
        })}
      </div>

      {tab === 'appearance' && (
        <Card className="p-6 space-y-6">
          <div className="space-y-2">
            <div className="text-sm font-semibold text-ink">主题模式</div>
            <div className="grid grid-cols-3 gap-2.5 max-w-md">
              {[
                ['auto', '跟随系统'],
                ['light', '浅色模式'],
                ['dark', '深色模式'],
              ].map(([val, label]) => (
                <button
                  key={val}
                  type="button"
                  onClick={() => setThemeMode(val)}
                  className={`py-2.5 px-3 rounded-xl border text-xs font-medium transition-colors cursor-pointer ${
                    themeMode === val
                      ? 'border-accent bg-accent/10 text-accent'
                      : 'border-line bg-surface text-ink-secondary hover:bg-subtle'
                  }`}
                >
                  {label}
                </button>
              ))}
            </div>
          </div>

          <div className="space-y-3">
            <div className="text-sm font-semibold text-ink">强调色预设</div>
            <div className="flex flex-wrap gap-2">
              {ACCENT_PRESETS.map((preset) => (
                <button
                  key={preset.name}
                  type="button"
                  onClick={() => {
                    setLightPrimary(preset.light);
                    setDarkPrimary(preset.dark);
                  }}
                  className="inline-flex items-center gap-2 px-3 py-1.5 rounded-lg border border-line bg-surface hover:bg-subtle text-xs text-ink cursor-pointer"
                >
                  <span className="w-3.5 h-3.5 rounded-full" style={{ backgroundColor: preset.light }} />
                  <span>{preset.name}</span>
                </button>
              ))}
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-2 gap-4 pt-2 max-w-md">
              <Field label="浅色模式强调色">
                <div className="flex items-center gap-2">
                  <input
                    type="color"
                    value={lightPrimary}
                    onChange={(e) => setLightPrimary(e.target.value)}
                    className="h-9 w-10 rounded border border-line bg-transparent cursor-pointer"
                  />
                  <Input value={lightPrimary} onChange={(e) => setLightPrimary(e.target.value)} className="font-mono text-xs" />
                </div>
              </Field>
              <Field label="深色模式强调色">
                <div className="flex items-center gap-2">
                  <input
                    type="color"
                    value={darkPrimary}
                    onChange={(e) => setDarkPrimary(e.target.value)}
                    className="h-9 w-10 rounded border border-line bg-transparent cursor-pointer"
                  />
                  <Input value={darkPrimary} onChange={(e) => setDarkPrimary(e.target.value)} className="font-mono text-xs" />
                </div>
              </Field>
            </div>
          </div>

          <div className="pt-2 border-t border-line">
            <Button variant="primary" size="sm" disabled={savingTheme} onClick={handleSaveTheme}>
              <Save className="w-3.5 h-3.5" />
              <span>{savingTheme ? '保存中...' : '保存外观设置'}</span>
            </Button>
          </div>
        </Card>
      )}

      {tab === 'system' && (
        <div className="space-y-5">
          <Card className="p-6 space-y-4">
            <div className="text-sm font-semibold text-ink">后台同步策略</div>
            <div className="flex flex-col sm:flex-row sm:items-end gap-3 max-w-md">
              <div className="flex-1">
                <Field label="供应商自动同步间隔（秒）" hint="允许范围 15–3600 秒">
                  <Input
                    type="number"
                    min={15}
                    max={3600}
                    value={syncInterval}
                    onChange={(e) => setSyncInterval(e.target.value)}
                  />
                </Field>
              </div>
              <Button
                variant="primary"
                disabled={saveSystemMutation.isPending}
                onClick={() => saveSystemMutation.mutate()}
              >
                <Save className="w-3.5 h-3.5" />
                <span>保存</span>
              </Button>
            </div>

            <div className="flex items-center gap-3 pt-2 border-t border-line text-xs text-ink-muted flex-wrap">
              <span>上次同步：{formatDateTime(settings?.lastProviderSyncAt)}</span>
              <span>下次计划：{formatDateTime(settings?.nextProviderSyncAt)}</span>
              <Button
                variant="secondary"
                size="sm"
                className="ml-auto"
                disabled={syncNowMutation.isPending}
                onClick={() => syncNowMutation.mutate()}
              >
                <RefreshCw className="w-3.5 h-3.5" />
                <span>立即同步</span>
              </Button>
            </div>
          </Card>

          {settings && (
            <Card className="p-6 space-y-3">
              <div className="text-sm font-semibold text-ink">运行环境信息</div>
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-3 text-xs">
                {[
                  ['FRPM 版本', settings.applicationVersion],
                  ['操作系统', `${settings.operatingSystem} (${settings.architecture})`],
                  ['系统描述', settings.operatingSystemDescription],
                  ['运行时框架', settings.frameworkDescription],
                  ['已运行时长', formatUptime(settings.uptimeSeconds)],
                  ['实例 ID', settings.instanceId],
                ].map(([k, v]) => (
                  <div key={k} className="p-3 rounded-lg bg-subtle/60 border border-line/60">
                    <div className="text-[11px] text-ink-muted">{k}</div>
                    <div className="font-mono text-xs text-ink mt-0.5 break-all">{v}</div>
                  </div>
                ))}
              </div>
            </Card>
          )}
        </div>
      )}

      {tab === 'security' && (
        <Card className="p-6 max-w-lg space-y-4">
          <div className="text-sm font-semibold text-ink">修改管理员密码</div>
          <p className="text-xs text-ink-muted">修改密码后，其他已登录设备上的会话将自动失效。</p>

          <Field label="当前密码" required>
            <Input
              type="password"
              value={currentPassword}
              onChange={(e) => setCurrentPassword(e.target.value)}
            />
          </Field>
          <Field label="新密码" hint="至少 8 位字符" required>
            <Input
              type="password"
              value={newPassword}
              onChange={(e) => setNewPassword(e.target.value)}
            />
          </Field>
          <Field label="确认新密码" required>
            <Input
              type="password"
              value={confirmPassword}
              onChange={(e) => setConfirmPassword(e.target.value)}
            />
          </Field>

          <Button
            variant="primary"
            size="sm"
            disabled={changePasswordMutation.isPending || !currentPassword || !newPassword}
            onClick={() => changePasswordMutation.mutate()}
          >
            <KeyRound className="w-3.5 h-3.5" />
            <span>{changePasswordMutation.isPending ? '保存中...' : '更新密码'}</span>
          </Button>
        </Card>
      )}
    </div>
  );
}
