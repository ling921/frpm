import React, { useEffect, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Cloud,
  ExternalLink,
  Pencil,
  Plus,
  RefreshCw,
  Trash2,
} from 'lucide-react';
import { toast } from 'sonner';
import { api } from '@/api/client';
import { useConfirm } from '@/context/ConfirmContext';
import type { BuiltInProviderDefinition, ProviderAccountModel, ProviderType } from '@/api/types';
import { Badge, Button, Card, EmptyState, Field, Input, Modal, Select, StatusDot } from '@/components/ui/primitives';
import { formatBandwidth, formatBytes, formatRelativeTime, providerLabel } from '@/lib/format';

export function ProvidersPage() {
  const queryClient = useQueryClient();
  const confirm = useConfirm();
  const [editorOpen, setEditorOpen] = useState(false);
  const [editing, setEditing] = useState<ProviderAccountModel | null>(null);

  const [providerType, setProviderType] = useState<ProviderType>(1);
  const [displayName, setDisplayName] = useState('');
  const [apiBaseUrl, setApiBaseUrl] = useState('');
  const [enabled, setEnabled] = useState(true);
  const [accessToken, setAccessToken] = useState('');
  const [clientId, setClientId] = useState('');
  const [clientSecret, setClientSecret] = useState('');

  const { data: accounts = [], isLoading } = useQuery({
    queryKey: ['providers'],
    queryFn: api.providers.list,
  });

  const { data: catalog = [] } = useQuery({
    queryKey: ['catalog-providers'],
    queryFn: api.catalog.providers,
  });

  useEffect(() => {
    const onMessage = (event: MessageEvent) => {
      if (event.origin !== window.location.origin) return;
      if (event.data?.type !== 'frpm:lolia-oauth') return;
      if (event.data.success) {
        toast.success(event.data.message || 'LoliaFrp OAuth 授权成功');
        setEditorOpen(false);
        queryClient.invalidateQueries({ queryKey: ['providers'] });
        queryClient.invalidateQueries({ queryKey: ['overview'] });
      } else {
        toast.error(event.data.message || 'OAuth 授权失败');
      }
    };
    window.addEventListener('message', onMessage);
    return () => window.removeEventListener('message', onMessage);
  }, [queryClient]);

  const currentDef = (type: ProviderType): BuiltInProviderDefinition | undefined =>
    catalog.find((c) => String(c.type) === String(type));

  const openCreate = () => {
    const first = catalog[0];
    setEditing(null);
    setProviderType(first?.type ?? 1);
    setDisplayName('');
    setApiBaseUrl(first?.defaultApiBaseUrl ?? 'https://api.natfrp.com/v4');
    setEnabled(true);
    setAccessToken('');
    setClientId('');
    setClientSecret('');
    setEditorOpen(true);
  };

  const openEdit = (acc: ProviderAccountModel) => {
    setEditing(acc);
    setProviderType(acc.providerType);
    setDisplayName(acc.displayName);
    setApiBaseUrl(acc.apiBaseUrl);
    setEnabled(acc.enabled);
    setAccessToken('');
    setClientId(acc.clientId ?? '');
    setClientSecret('');
    setEditorOpen(true);
  };

  const saveMutation = useMutation({
    mutationFn: () =>
      api.providers.save({
        id: editing?.id ?? null,
        providerType,
        displayName: displayName.trim(),
        apiBaseUrl: apiBaseUrl.trim(),
        enabled,
        accessToken: accessToken.trim() || null,
        clientId: clientId.trim() || null,
        clientSecret: clientSecret.trim() || null,
      }),
    onSuccess: () => {
      toast.success(editing ? '账号已更新' : '供应商账号已添加');
      setEditorOpen(false);
      queryClient.invalidateQueries({ queryKey: ['providers'] });
      queryClient.invalidateQueries({ queryKey: ['overview'] });
    },
    onError: (e: any) => toast.error(e?.message || '保存失败'),
  });

  const syncMutation = useMutation({
    mutationFn: (id: string) => api.providers.sync(id),
    onSuccess: () => {
      toast.success('远端隧道已同步');
      queryClient.invalidateQueries({ queryKey: ['providers'] });
      queryClient.invalidateQueries({ queryKey: ['tunnels'] });
      queryClient.invalidateQueries({ queryKey: ['overview'] });
    },
    onError: (e: any) => toast.error(e?.message || '同步失败'),
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => api.providers.delete(id),
    onSuccess: () => {
      toast.success('已删除供应商账号');
      queryClient.invalidateQueries({ queryKey: ['providers'] });
      queryClient.invalidateQueries({ queryKey: ['tunnels'] });
      queryClient.invalidateQueries({ queryKey: ['overview'] });
    },
    onError: (e: any) => toast.error(e?.message || '删除失败'),
  });

  const startOAuthMutation = useMutation({
    mutationFn: async () => {
      const callbackUrl = `${window.location.origin}/oauth/lolia/callback`;
      return api.providers.startLoliaOAuth({
        accountId: editing?.id ?? null,
        displayName: displayName.trim() || 'LoliaFrp',
        apiBaseUrl: apiBaseUrl.trim(),
        clientId: clientId.trim(),
        clientSecret: clientSecret.trim() || null,
        callbackUrl,
        enabled,
      });
    },
    onSuccess: (res) => {
      window.open(res.authorizationUrl, 'frpm-lolia-oauth', 'width=560,height=720');
    },
    onError: (e: any) => toast.error(e?.message || '无法发起 OAuth 授权'),
  });

  const isLolia = providerType === 2 || providerType === 'LoliaFrp';

  return (
    <div className="flex-1 flex flex-col gap-6">
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
        <div>
          <h1 className="text-xl font-semibold tracking-tight text-ink">供应商账号</h1>
          <p className="text-xs text-ink-muted mt-0.5">管理 SakuraFrp、LoliaFrp 与 ME Frp 凭据与远端资源同步</p>
        </div>
        <Button variant="primary" size="sm" onClick={openCreate}>
          <Plus className="w-3.5 h-3.5" />
          <span>添加账号</span>
        </Button>
      </div>

      {isLoading ? (
        <div className="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-3 gap-4 animate-pulse">
          {[1, 2, 3].map((i) => (
            <div key={i} className="h-48 bg-surface border border-line rounded-xl" />
          ))}
        </div>
      ) : accounts.length === 0 ? (
        <EmptyState
          icon={<Cloud className="w-5 h-5" />}
          title="尚未配置任何供应商账号"
          description="添加 SakuraFrp、LoliaFrp 或 ME Frp 账号后，FRPM 将自动同步节点与隧道列表。"
          action={
            <Button variant="primary" size="sm" onClick={openCreate}>
              <Plus className="w-3.5 h-3.5" />
              <span>添加第一个账号</span>
            </Button>
          }
        />
      ) : (
        <div className="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-3 gap-4 content-start flex-1">
          {accounts.map((acc) => {
            const hasQuota = acc.trafficLimitBytes != null && acc.trafficLimitBytes > 0;
            const used = acc.trafficUsedBytes ?? 0;
            const pct = hasQuota ? Math.min(100, Math.round((used / acc.trafficLimitBytes!) * 100)) : 0;
            return (
              <Card key={acc.id} className="p-5 flex flex-col justify-between gap-4">
                <div className="space-y-3">
                  <div className="flex items-start justify-between gap-2">
                    <div className="min-w-0">
                      <div className="flex items-center gap-2">
                        <StatusDot
                          tone={
                            acc.lastSyncSucceeded === false
                              ? 'danger'
                              : acc.enabled
                                ? 'running'
                                : 'neutral'
                          }
                        />
                        <h3 className="text-sm font-semibold text-ink truncate">{acc.displayName}</h3>
                      </div>
                      <div className="flex items-center gap-1.5 mt-1.5 flex-wrap">
                        <Badge tone="accent">{providerLabel(acc.providerType)}</Badge>
                        {acc.userRole && <Badge tone="neutral">{acc.userRole}</Badge>}
                        {!acc.enabled && <Badge tone="warning">已停用</Badge>}
                      </div>
                    </div>
                    <span className="text-xs font-mono text-ink-muted shrink-0">{acc.tunnelCount} 隧道</span>
                  </div>

                  {hasQuota && (
                    <div className="space-y-1">
                      <div className="flex justify-between text-xs text-ink-muted">
                        <span>流量配额</span>
                        <span className="font-mono">
                          {formatBytes(used)} / {formatBytes(acc.trafficLimitBytes)}
                        </span>
                      </div>
                      <div className="h-1.5 rounded-full bg-subtle overflow-hidden">
                        <div
                          className={`h-full rounded-full ${pct >= 90 ? 'bg-danger' : pct >= 75 ? 'bg-warning' : 'bg-accent'}`}
                          style={{ width: `${pct}%` }}
                        />
                      </div>
                    </div>
                  )}

                  <div className="text-xs text-ink-muted space-y-1">
                    {acc.bandwidthLimitBytes != null && acc.bandwidthLimitBytes > 0 && (
                      <div>带宽上限：{formatBandwidth(acc.bandwidthLimitBytes)}</div>
                    )}
                    <div>上次同步：{formatRelativeTime(acc.lastSyncAt)}</div>
                    {acc.lastSyncSucceeded === false && acc.lastSyncMessage && (
                      <div className="text-danger text-[11px] bg-danger/10 border border-danger/20 rounded-md px-2.5 py-1.5">
                        {acc.lastSyncMessage}
                      </div>
                    )}
                  </div>
                </div>

                <div className="pt-3 border-t border-line flex items-center justify-between gap-2">
                  <Button
                    variant="secondary"
                    size="sm"
                    onClick={() => syncMutation.mutate(acc.id)}
                    disabled={syncMutation.isPending}
                  >
                    <RefreshCw className="w-3.5 h-3.5" />
                    <span>同步</span>
                  </Button>
                  <div className="flex items-center gap-1">
                    <Button variant="ghost" size="icon" onClick={() => openEdit(acc)} title="编辑">
                      <Pencil className="w-3.5 h-3.5" />
                    </Button>
                    <Button
                      variant="ghost"
                      size="icon"
                      onClick={async () => {
                        const ok = await confirm({
                          title: '删除供应商账号',
                          description: `确定删除供应商账号「${acc.displayName}」及其本地同步记录吗？此操作不会删除远端隧道。`,
                          confirmText: '确认删除',
                        });
                        if (ok) deleteMutation.mutate(acc.id);
                      }}
                      title="删除"
                    >
                      <Trash2 className="w-3.5 h-3.5 text-danger" />
                    </Button>
                  </div>
                </div>
              </Card>
            );
          })}
        </div>
      )}

      <Modal
        open={editorOpen}
        onClose={() => setEditorOpen(false)}
        title={editing ? '编辑供应商账号' : '添加供应商账号'}
        description="凭据将使用本机 DataProtection 密钥加密存储。"
        footer={
          <>
            <Button variant="ghost" onClick={() => setEditorOpen(false)}>
              取消
            </Button>
            <Button
              variant="primary"
              onClick={() => saveMutation.mutate()}
              disabled={saveMutation.isPending || !displayName.trim()}
            >
              {saveMutation.isPending ? '保存中...' : '保存账号'}
            </Button>
          </>
        }
      >
        <div className="space-y-4">
          <Field label="供应商类型" required>
            <Select
              disabled={Boolean(editing)}
              value={String(providerType)}
              onChange={(e) => {
                const nextType = Number(e.target.value) as ProviderType;
                setProviderType(nextType);
                const def = currentDef(nextType);
                if (def) setApiBaseUrl(def.defaultApiBaseUrl);
              }}
            >
              {(catalog.length > 0
                ? catalog
                : [
                    { type: 1 as ProviderType, displayName: 'SakuraFrp', defaultApiBaseUrl: 'https://api.natfrp.com/v4' },
                    { type: 2 as ProviderType, displayName: 'LoliaFrp', defaultApiBaseUrl: 'https://api.lolia.link/api/v1' },
                    { type: 3 as ProviderType, displayName: 'ME Frp', defaultApiBaseUrl: 'https://api.mefrp.com/api' },
                  ]
              ).map((item) => (
                <option key={String(item.type)} value={String(item.type)}>
                  {item.displayName}
                </option>
              ))}
            </Select>
          </Field>

          <Field label="账号显示名称" required>
            <Input
              value={displayName}
              onChange={(e) => setDisplayName(e.target.value)}
              placeholder="例如：主账号"
            />
          </Field>

          <Field label="API 基础地址" required>
            <Input value={apiBaseUrl} onChange={(e) => setApiBaseUrl(e.target.value)} />
          </Field>

          <Field
            label="访问令牌 (Access Token)"
            hint={editing ? '留空表示保持原有令牌不变' : '请从对应供应商控制台获取 API Token'}
          >
            <Input
              type="password"
              value={accessToken}
              onChange={(e) => setAccessToken(e.target.value)}
              placeholder={editing ? '••••••••（留空不变）' : '输入访问令牌'}
            />
          </Field>

          {isLolia && (
            <div className="p-3.5 rounded-xl bg-subtle/70 border border-line space-y-3">
              <div className="text-xs font-medium text-ink">LoliaFrp OAuth 授权（可选）</div>
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                <Field label="Client ID">
                  <Input value={clientId} onChange={(e) => setClientId(e.target.value)} placeholder="OAuth Client ID" />
                </Field>
                <Field label="Client Secret">
                  <Input
                    type="password"
                    value={clientSecret}
                    onChange={(e) => setClientSecret(e.target.value)}
                    placeholder={editing?.hasClientSecret ? '已保存（留空不变）' : '可选'}
                  />
                </Field>
              </div>
              <Button
                variant="secondary"
                size="sm"
                disabled={!clientId.trim() || startOAuthMutation.isPending}
                onClick={() => startOAuthMutation.mutate()}
              >
                <ExternalLink className="w-3.5 h-3.5" />
                <span>使用 LoliaFrp OAuth 授权</span>
              </Button>
            </div>
          )}

          <label className="flex items-center gap-2 text-xs text-ink-secondary cursor-pointer">
            <input
              type="checkbox"
              checked={enabled}
              onChange={(e) => setEnabled(e.target.checked)}
              className="rounded border-line accent-accent"
            />
            <span>启用此账号并参与后台自动同步</span>
          </label>
        </div>
      </Modal>
    </div>
  );
}
