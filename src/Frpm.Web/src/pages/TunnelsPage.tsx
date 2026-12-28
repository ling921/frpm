import React, { useEffect, useMemo, useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  CheckCircle2,
  Copy,
  Eye,
  EyeOff,
  Pencil,
  Pin,
  PinOff,
  Play,
  Plus,
  Search,
  Server,
  Square,
  Terminal,
  Trash2,
  Waypoints,
  Wifi,
  Zap,
} from 'lucide-react';
import { toast } from 'sonner';
import { api } from '@/api/client';
import { useConfirm } from '@/context/ConfirmContext';
import type { LocalEndpointTestResult, ProviderNodeModel, TunnelModel } from '@/api/types';
import {
  Badge,
  Button,
  Card,
  Drawer,
  EmptyState,
  Field,
  Input,
  Modal,
  Select,
  StatusDot,
} from '@/components/ui/primitives';
import { AddressList } from '@/components/ui/AddressList';
import {
  formatBytes,
  isTunnelFailed,
  isTunnelRunning,
  providerLabel,
  runtimeStateInfo,
  tunnelLocalEndpoint,
  tunnelPublicAddresses,
} from '@/lib/format';

export function TunnelsPage() {
  const navigate = useNavigate();
  const [searchParams, setSearchParams] = useSearchParams();
  const queryClient = useQueryClient();
  const confirm = useConfirm();

  const [search, setSearch] = useState('');
  const [statusFilter, setStatusFilter] = useState<'all' | 'running' | 'stopped' | 'issue' | 'hidden'>(
    (searchParams.get('status') as any) || 'all',
  );
  const [providerFilter, setProviderFilter] = useState<string>('all');
  const [selectedIds, setSelectedIds] = useState<string[]>([]);

  // Editor drawer state
  const [drawerOpen, setDrawerOpen] = useState(false);
  const [editing, setEditing] = useState<TunnelModel | null>(null);
  const [accountId, setAccountId] = useState('');
  const [name, setName] = useState('');
  const [remark, setRemark] = useState('');
  const [type, setType] = useState('tcp');
  const [nodeId, setNodeId] = useState('');
  const [nodeName, setNodeName] = useState('');
  const [localAddress, setLocalAddress] = useState('127.0.0.1');
  const [localPort, setLocalPort] = useState('');
  const [remotePort, setRemotePort] = useState('');
  const [customDomain, setCustomDomain] = useState('');
  const [probeResult, setProbeResult] = useState<LocalEndpointTestResult | null>(null);

  // Node selector modal
  const [nodeModalOpen, setNodeModalOpen] = useState(false);
  const [nodeSearch, setNodeSearch] = useState('');
  const [nodeRegion, setNodeRegion] = useState('ALL');
  const [nodeProtocolFilter, setNodeProtocolFilter] = useState<string>('all');
  const [onlyOnlineNodes, setOnlyOnlineNodes] = useState(true);

  const { data: tunnels = [], isLoading } = useQuery({
    queryKey: ['tunnels'],
    queryFn: api.tunnels.list,
    refetchInterval: 5000,
  });

  const { data: accounts = [] } = useQuery({
    queryKey: ['providers'],
    queryFn: api.providers.list,
  });

  const { data: localAddresses = ['127.0.0.1'] } = useQuery({
    queryKey: ['local-addresses'],
    queryFn: api.tunnels.localAddresses,
    enabled: drawerOpen,
  });

  const { data: nodes = [], isLoading: nodesLoading } = useQuery({
    queryKey: ['provider-nodes', accountId],
    queryFn: () => api.providers.nodes(accountId),
    enabled: nodeModalOpen && Boolean(accountId),
  });

  useEffect(() => {
    if (searchParams.get('create') === '1' && accounts.length > 0 && !drawerOpen) {
      openCreate();
      searchParams.delete('create');
      setSearchParams(searchParams, { replace: true });
    }
  }, [searchParams, accounts]);

  const invalidate = () => {
    queryClient.invalidateQueries({ queryKey: ['tunnels'] });
    queryClient.invalidateQueries({ queryKey: ['overview'] });
  };

  const selectedAccount = accounts.find((a) => a.id === accountId);
  const protocols = selectedAccount?.capabilities.protocols ??
    selectedAccount?.capabilities.supportedProtocols ?? ['tcp', 'udp', 'http', 'https'];
  const isDomainType = type === 'http' || type === 'https';

  const openCreate = () => {
    const firstAcc = accounts[0];
    setEditing(null);
    setAccountId(firstAcc?.id ?? '');
    setName('');
    setRemark('');
    setType('tcp');
    setNodeId('');
    setNodeName('');
    setLocalAddress('127.0.0.1');
    setLocalPort('');
    setRemotePort('');
    setCustomDomain('');
    setProbeResult(null);
    setDrawerOpen(true);
  };

  const openEdit = (t: TunnelModel) => {
    setEditing(t);
    setAccountId(t.providerAccountId);
    setName(t.name);
    setRemark(t.remark ?? '');
    setType(t.type);
    setNodeId(t.nodeId ?? '');
    setNodeName(t.nodeName ?? t.nodeId ?? '');
    setLocalAddress(t.localAddress ?? '127.0.0.1');
    setLocalPort(t.localPort ? String(t.localPort) : '');
    setRemotePort('');
    setCustomDomain(t.providerDomain ?? '');
    setProbeResult(null);
    setDrawerOpen(true);
  };

  const isDesiredRunning = (t: TunnelModel) => t.desiredState === 1 || t.desiredState === 'Running';

  const visibleTunnels = useMemo(() => tunnels.filter((t) => !t.isHidden), [tunnels]);
  const hiddenCount = useMemo(() => tunnels.filter((t) => t.isHidden).length, [tunnels]);

  const filtered = useMemo(() => {
    const q = search.trim().toLowerCase();
    return tunnels
      .filter((t) => {
        if (statusFilter === 'hidden') {
          if (!t.isHidden) return false;
        } else {
          if (t.isHidden) return false;
          if (statusFilter === 'running' && !isTunnelRunning(t.runtimeState)) return false;
          if (statusFilter === 'stopped' && (isTunnelRunning(t.runtimeState) || isTunnelFailed(t.runtimeState))) return false;
          if (statusFilter === 'issue' && !isTunnelFailed(t.runtimeState) && t.remoteState !== 3 && t.remoteState !== 'RemoteMissing')
            return false;
        }
        if (providerFilter !== 'all' && t.providerAccountId !== providerFilter) return false;
        if (!q) return true;
        return (
          t.name.toLowerCase().includes(q) ||
          (t.remark || '').toLowerCase().includes(q) ||
          (t.remoteAddress || '').toLowerCase().includes(q) ||
          (t.nodeName || '').toLowerCase().includes(q) ||
          (t.localAddress || '').toLowerCase().includes(q) ||
          String(t.localPort || '').includes(q)
        );
      })
      .sort((a, b) => (b.isPinned ? 1 : 0) - (a.isPinned ? 1 : 0));
  }, [tunnels, search, statusFilter, providerFilter]);

  const toggleMutation = useMutation({
    mutationFn: ({ id, start }: { id: string; start: boolean }) =>
      start ? api.tunnels.start(id) : api.tunnels.stop(id),
    onSuccess: (_, v) => {
      toast.success(v.start ? '已启动隧道' : '已停止隧道并取消自启');
      invalidate();
    },
    onError: (e: any) => toast.error(e?.message || '操作失败'),
  });

  const hideMutation = useMutation({
    mutationFn: ({ id, isHidden }: { id: string; isHidden: boolean }) =>
      api.tunnels.setHidden(id, isHidden),
    onSuccess: (_, v) => {
      toast.success(v.isHidden ? '已在本机隐藏该隧道' : '已恢复显示该隧道');
      invalidate();
    },
    onError: (e: any) => toast.error(e?.message || '操作失败'),
  });

  const pinMutation = useMutation({
    mutationFn: ({ id, isPinned }: { id: string; isPinned: boolean }) =>
      api.tunnels.setPinned(id, isPinned),
    onSuccess: (_, v) => {
      toast.success(v.isPinned ? '已置顶该隧道' : '已取消置顶');
      invalidate();
    },
    onError: (e: any) => toast.error(e?.message || '操作失败'),
  });

  const kickMutation = useMutation({
    mutationFn: (id: string) => api.tunnels.kick(id),
    onSuccess: () => {
      toast.success('已强制下线隧道');
      invalidate();
    },
    onError: (e: any) => toast.error(e?.message || '强制下线失败'),
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => api.tunnels.delete(id),
    onSuccess: () => {
      toast.success('隧道已删除');
      invalidate();
    },
    onError: (e: any) => toast.error(e?.message || '删除失败'),
  });

  const batchMutation = useMutation({
    mutationFn: async (action: 'start' | 'stop' | 'kick' | 'delete' | 'hide' | 'unhide') => {
      if (action === 'start') return api.tunnels.batchStart(selectedIds);
      if (action === 'stop') return api.tunnels.batchStop(selectedIds);
      if (action === 'kick') return api.tunnels.batchKick(selectedIds);
      if (action === 'hide') return api.tunnels.batchHidden(selectedIds, true);
      if (action === 'unhide') return api.tunnels.batchHidden(selectedIds, false);
      return api.tunnels.batchDelete(selectedIds);
    },
    onSuccess: (res) => {
      if (res.errors.length > 0) {
        toast.warning(`成功 ${res.successCount} 条，失败 ${res.errors.length} 条：${res.errors[0]}`);
      } else {
        toast.success(`批量操作完成（${res.successCount} 条）`);
      }
      setSelectedIds([]);
      invalidate();
    },
    onError: (e: any) => toast.error(e?.message || '批量操作失败'),
  });

  const saveMutation = useMutation({
    mutationFn: () =>
      api.tunnels.save({
        providerAccountId: accountId,
        tunnelId: editing?.id ?? null,
        remoteId: editing?.remoteId ?? null,
        name: name.trim(),
        remark: remark.trim() || null,
        type,
        nodeId: nodeId || null,
        localAddress: localAddress.trim(),
        localPort: localPort ? Number(localPort) : null,
        remotePort: remotePort ? Number(remotePort) : null,
        customDomain: isDomainType ? customDomain.trim() : null,
      }),
    onSuccess: () => {
      toast.success(editing ? '隧道配置已更新' : '隧道已创建');
      setDrawerOpen(false);
      invalidate();
    },
    onError: (e: any) => toast.error(e?.message || '保存失败'),
  });

  const probeMutation = useMutation({
    mutationFn: () =>
      api.tunnels.testLocalEndpoint({
        address: localAddress.trim(),
        port: localPort ? Number(localPort) : null,
        tunnelType: type,
      }),
    onSuccess: (res) => setProbeResult(res),
    onError: (e: any) => toast.error(e?.message || '连通性测试失败'),
  });

  const parseNodeProtocols = (allowedTypes?: string | null): string[] => {
    if (!allowedTypes) return [];
    return allowedTypes
      .split(/[,;/|\s]+/)
      .map((s) => s.trim().toLowerCase())
      .filter(Boolean);
  };

  const nodeSupportsProtocol = (node: ProviderNodeModel, proto: string): boolean => {
    if (!proto || proto === 'all') return true;
    const supported = parseNodeProtocols(node.allowedTypes);
    if (supported.length === 0) return true; // provider did not restrict explicitly
    if (proto === 'tcp+udp') {
      return supported.includes('tcp+udp') || (supported.includes('tcp') && supported.includes('udp'));
    }
    return supported.includes(proto.toLowerCase());
  };

  const regionGroupLabel = (group: string): string => {
    switch (group) {
      case 'ALL':
        return '全部地区';
      case 'CN':
        return '中国大陆';
      case 'HK_MO_TW':
        return '港澳台';
      case 'APAC':
        return '亚太其他';
      case 'GLOBAL':
        return '欧美及海外';
      default:
        return group;
    }
  };

  const openNodeModal = () => {
    setNodeSearch('');
    setNodeRegion('ALL');
    setNodeProtocolFilter(type ? type.toLowerCase() : 'all');
    setOnlyOnlineNodes(true);
    setNodeModalOpen(true);
  };

  const nodeProtocolOptions = useMemo(() => {
    const set = new Set<string>();
    protocols.forEach((p) => set.add(p.toLowerCase()));
    nodes.forEach((n) => parseNodeProtocols(n.allowedTypes).forEach((p) => set.add(p)));
    return Array.from(set);
  }, [protocols, nodes]);

  const regions = useMemo(() => {
    const order: Record<string, number> = { ALL: 0, CN: 1, HK_MO_TW: 2, APAC: 3, GLOBAL: 4 };
    const set = new Set<string>(['ALL']);
    nodes.forEach((n) => set.add(n.regionGroup || n.region || '其他'));
    return Array.from(set).sort((a, b) => (order[a] ?? 9) - (order[b] ?? 9));
  }, [nodes]);

  const filteredNodes = useMemo(() => {
    const q = nodeSearch.trim().toLowerCase();
    return nodes.filter((n) => {
      if (onlyOnlineNodes && !n.isOnline) return false;
      if (!nodeSupportsProtocol(n, nodeProtocolFilter)) return false;
      const grp = n.regionGroup || n.region || '其他';
      if (nodeRegion !== 'ALL' && grp !== nodeRegion) return false;
      if (!q) return true;
      return (
        n.name.toLowerCase().includes(q) ||
        (n.address || '').toLowerCase().includes(q) ||
        (n.description || '').toLowerCase().includes(q) ||
        (n.allowedTypes || '').toLowerCase().includes(q)
      );
    });
  }, [nodes, nodeSearch, nodeRegion, nodeProtocolFilter, onlyOnlineNodes]);

  const allFilteredSelected =
    filtered.length > 0 && filtered.every((t) => selectedIds.includes(t.id));

  const toggleAll = () => {
    if (allFilteredSelected) {
      setSelectedIds([]);
    } else {
      setSelectedIds(filtered.map((t) => t.id));
    }
  };

  const toggleSelect = (id: string) => {
    setSelectedIds((prev) => (prev.includes(id) ? prev.filter((x) => x !== id) : [...prev, id]));
  };

  return (
    <div className="flex-1 min-h-0 flex flex-col gap-5">
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 shrink-0">
        <div>
          <h1 className="text-xl font-semibold tracking-tight text-ink">隧道管理</h1>
          <p className="text-xs text-ink-muted mt-0.5">
            共 {visibleTunnels.length} 条可见隧道{hiddenCount > 0 ? `（已隐藏 ${hiddenCount} 条）` : ''} · 支持置顶、本机隐藏与批量控制
          </p>
        </div>
        <Button variant="primary" size="sm" onClick={openCreate} disabled={accounts.length === 0}>
          <Plus className="w-3.5 h-3.5" />
          <span>新建隧道</span>
        </Button>
      </div>

      {/* Filter Bar */}
      <div className="flex flex-col md:flex-row items-stretch md:items-center gap-2.5 shrink-0">
        <div className="relative flex-1 max-w-sm">
          <Search className="w-4 h-4 text-ink-muted absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none" />
          <Input
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            placeholder="搜索隧道名、地址、端口或节点..."
            className="pl-9"
          />
        </div>

        <div className="flex items-center gap-1 p-1 rounded-lg bg-subtle border border-line self-start max-w-full overflow-x-auto">
          {(
            [
              ['all', `全部 (${visibleTunnels.length})`],
              ['running', '运行中'],
              ['stopped', '已停止'],
              ['issue', '异常'],
              ['hidden', `已隐藏 (${hiddenCount})`],
            ] as const
          ).map(([val, label]) => (
            <button
              key={val}
              type="button"
              onClick={() => {
                setStatusFilter(val);
                setSelectedIds([]);
              }}
              className={`px-2.5 py-1 rounded-md text-xs font-medium whitespace-nowrap shrink-0 transition-colors cursor-pointer ${
                statusFilter === val
                  ? 'bg-surface text-ink shadow-2xs'
                  : 'text-ink-muted hover:text-ink'
              }`}
            >
              {label}
            </button>
          ))}
        </div>

        {accounts.length > 1 && (
          <Select
            value={providerFilter}
            onChange={(e) => setProviderFilter(e.target.value)}
            className="md:w-48"
          >
            <option value="all">全部供应商账号</option>
            {accounts.map((a) => (
              <option key={a.id} value={a.id}>
                {a.displayName} ({providerLabel(a.providerType)})
              </option>
            ))}
          </Select>
        )}
      </div>

      {/* Table */}
      {isLoading ? (
        <Card className="p-6 space-y-3 animate-pulse">
          {[1, 2, 3, 4].map((i) => (
            <div key={i} className="h-12 bg-subtle rounded-lg" />
          ))}
        </Card>
      ) : filtered.length === 0 ? (
        <EmptyState
          icon={<Waypoints className="w-5 h-5" />}
          title={tunnels.length === 0 ? '暂无隧道' : '没有匹配的隧道'}
          description={
            tunnels.length === 0
              ? '请先在「供应商」页添加账号并同步，或直接点击右上角创建新隧道。'
              : '请调整搜索关键字或筛选条件。'
          }
          action={
            tunnels.length === 0 && accounts.length > 0 ? (
              <Button variant="primary" size="sm" onClick={openCreate}>
                <Plus className="w-3.5 h-3.5" />
                <span>新建隧道</span>
              </Button>
            ) : undefined
          }
        />
      ) : (
        <>
          {/* Mobile Card View (< md) */}
          <div className="md:hidden space-y-2.5">
            {filtered.map((t) => {
              const state = runtimeStateInfo(t.runtimeState);
              const running = isTunnelRunning(t.runtimeState);
              const failed = isTunnelFailed(t.runtimeState);
              const pendingAutoStart = failed && isDesiredRunning(t);
              const addresses = tunnelPublicAddresses(t);
              const local = tunnelLocalEndpoint(t);
              const todayBytes = (t.todayTrafficInBytes || 0) + (t.todayTrafficOutBytes || 0);
              const acc = accounts.find((a) => a.id === t.providerAccountId);
              return (
                <Card key={t.id} className="p-3.5 space-y-2.5">
                  <div className="flex items-start justify-between gap-2">
                    <div className="flex items-start gap-2.5 min-w-0">
                      <input
                        type="checkbox"
                        checked={selectedIds.includes(t.id)}
                        onChange={() => toggleSelect(t.id)}
                        className="mt-1 rounded border-line accent-accent cursor-pointer shrink-0"
                      />
                      <div className="min-w-0">
                        <div className="flex items-center gap-1.5 flex-wrap">
                          {t.isPinned && !t.isHidden && (
                            <Pin className="w-3.5 h-3.5 text-accent shrink-0" />
                          )}
                          <span className="font-medium text-sm text-ink truncate">{t.name}</span>
                          <Badge tone="neutral" className="uppercase font-mono text-[10px] py-0">
                            {t.type}
                          </Badge>
                        </div>
                        <div className="text-[11px] text-ink-muted mt-0.5 truncate">
                          {t.providerAccountName} · {t.nodeName || t.nodeId || '未指定节点'}
                        </div>
                      </div>
                    </div>
                    <div className="flex items-center gap-1 shrink-0">
                      <Badge tone={state.tone}>
                        <StatusDot tone={state.tone} pulse={running} />
                        <span>{state.label}</span>
                      </Badge>
                      {pendingAutoStart && (
                        <Badge tone="warning" className="text-[10px] py-0">
                          待自启
                        </Badge>
                      )}
                    </div>
                  </div>

                  <div className="space-y-1.5 text-xs">
                    {addresses.length > 0 && (
                      <div className="flex items-center gap-2">
                        <span className="text-ink-muted shrink-0">公网</span>
                        <AddressList addresses={addresses} />
                      </div>
                    )}
                    <div className="flex items-center justify-between gap-2 text-ink-secondary">
                      <span className="font-mono truncate">→ {local}</span>
                      <span className="font-mono text-[11px] text-ink-muted shrink-0">
                        {todayBytes > 0 ? `今日 ${formatBytes(todayBytes)}` : ''}
                      </span>
                    </div>
                    {failed && t.runtimeMessage && (
                      <div className="text-[11px] text-danger bg-danger/10 rounded-md px-2.5 py-1.5 break-words">
                        {t.runtimeMessage}
                      </div>
                    )}
                  </div>

                  <div className="pt-2 border-t border-line flex items-center justify-between gap-2 flex-wrap">
                    <div className="flex items-center gap-1.5">
                      {pendingAutoStart && (
                        <Button
                          variant="secondary"
                          size="sm"
                          disabled={toggleMutation.isPending}
                          onClick={() => toggleMutation.mutate({ id: t.id, start: false })}
                        >
                          <Square className="w-3 h-3 text-warning" />
                          <span>停止自启</span>
                        </Button>
                      )}
                      <Button
                        variant={running ? 'secondary' : 'primary'}
                        size="sm"
                        disabled={toggleMutation.isPending}
                        onClick={() => toggleMutation.mutate({ id: t.id, start: !running })}
                      >
                        {running ? <Square className="w-3 h-3" /> : <Play className="w-3 h-3" />}
                        <span>{running ? '停止' : '启动'}</span>
                      </Button>
                    </div>
                    <div className="flex items-center gap-0.5">
                      {!t.isHidden && (
                        <Button
                          variant="ghost"
                          size="icon"
                          onClick={() => pinMutation.mutate({ id: t.id, isPinned: !t.isPinned })}
                          title={t.isPinned ? '取消置顶' : '置顶'}
                        >
                          {t.isPinned ? <PinOff className="w-3.5 h-3.5 text-accent" /> : <Pin className="w-3.5 h-3.5" />}
                        </Button>
                      )}
                      <Button
                        variant="ghost"
                        size="icon"
                        onClick={async () => {
                          if (!t.isHidden && (running || pendingAutoStart)) {
                            const ok = await confirm({
                              title: '隐藏隧道',
                              description: `隐藏「${t.name}」将同时停止该隧道在本机的运行并取消自启，不会影响远端及其他设备。确定继续吗？`,
                              confirmText: '确认隐藏',
                            });
                            if (!ok) return;
                          }
                          hideMutation.mutate({ id: t.id, isHidden: !t.isHidden });
                        }}
                        title={t.isHidden ? '取消隐藏' : '在本机隐藏'}
                      >
                        {t.isHidden ? <Eye className="w-3.5 h-3.5 text-accent" /> : <EyeOff className="w-3.5 h-3.5" />}
                      </Button>
                      <Button variant="ghost" size="icon" onClick={() => navigate(`/runs?tunnelId=${t.id}`)} title="查看日志">
                        <Terminal className="w-3.5 h-3.5" />
                      </Button>
                      <Button variant="ghost" size="icon" onClick={() => openEdit(t)} title="编辑">
                        <Pencil className="w-3.5 h-3.5" />
                      </Button>
                      {acc?.capabilities.supportsKick && (
                        <Button variant="ghost" size="icon" onClick={() => kickMutation.mutate(t.id)} title="强制下线">
                          <Zap className="w-3.5 h-3.5 text-warning" />
                        </Button>
                      )}
                      <Button
                        variant="ghost"
                        size="icon"
                        onClick={async () => {
                          const ok = await confirm({
                            title: '删除隧道',
                            description: `确定删除隧道「${t.name}」吗？若远端仍存在该隧道，也将同步停止并删除远端配置。`,
                            confirmText: '确认删除',
                          });
                          if (ok) deleteMutation.mutate(t.id);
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

          {/* Desktop Table View (>= md) */}
          <Card className="hidden md:flex flex-1 min-h-0 flex-col overflow-hidden">
          <div className="overflow-auto flex-1">
            <table className="w-full text-left border-collapse">
              <thead className="sticky top-0 z-10 bg-subtle shadow-[inset_0_-1px_0_var(--border-default)]">
                <tr className="text-[11px] font-medium text-ink-muted uppercase tracking-wider">
                  <th className="py-2.5 pl-4 pr-2 w-9">
                    <input
                      type="checkbox"
                      checked={allFilteredSelected}
                      onChange={toggleAll}
                      className="rounded border-line accent-accent cursor-pointer"
                    />
                  </th>
                  <th className="py-2.5 px-3">隧道 / 供应商</th>
                  <th className="py-2.5 px-3">状态</th>
                  <th className="py-2.5 px-3">公网地址</th>
                  <th className="py-2.5 px-3">本地目标</th>
                  <th className="py-2.5 px-3">今日流量</th>
                  <th className="py-2.5 pl-3 pr-4 text-right">操作</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-line text-sm">
                {filtered.map((t) => {
                  const state = runtimeStateInfo(t.runtimeState);
                  const running = isTunnelRunning(t.runtimeState);
                  const failed = isTunnelFailed(t.runtimeState);
                  const pendingAutoStart = failed && isDesiredRunning(t);
                  const addresses = tunnelPublicAddresses(t);
                  const local = tunnelLocalEndpoint(t);
                  const todayBytes = (t.todayTrafficInBytes || 0) + (t.todayTrafficOutBytes || 0);
                  const acc = accounts.find((a) => a.id === t.providerAccountId);
                  return (
                    <tr key={t.id} className="hover:bg-subtle/40 transition-colors">
                      <td className="py-3 pl-4 pr-2 align-middle">
                        <input
                          type="checkbox"
                          checked={selectedIds.includes(t.id)}
                          onChange={() => toggleSelect(t.id)}
                          className="rounded border-line accent-accent cursor-pointer"
                        />
                      </td>
                      <td className="py-3 px-3 align-middle">
                        <div className="flex items-center gap-2">
                          {t.isPinned && !t.isHidden && (
                            <Pin className="w-3.5 h-3.5 text-accent shrink-0" />
                          )}
                          <span className="font-medium text-ink">{t.name}</span>
                          <Badge tone="neutral" className="uppercase font-mono text-[10px] py-0">
                            {t.type}
                          </Badge>
                        </div>
                        <div className="text-[11px] text-ink-muted mt-0.5">
                          {t.providerAccountName} · {t.nodeName || t.nodeId || '未指定节点'}
                        </div>
                        {failed && t.runtimeMessage && (
                          <div className="text-[11px] text-danger mt-0.5 max-w-md truncate" title={t.runtimeMessage}>
                            {t.runtimeMessage}
                          </div>
                        )}
                      </td>
                      <td className="py-3 px-3 align-middle whitespace-nowrap">
                        <div className="inline-flex items-center gap-1.5">
                          <Badge tone={state.tone}>
                            <StatusDot tone={state.tone} pulse={running} />
                            <span>{state.label}</span>
                          </Badge>
                          {pendingAutoStart && (
                            <Badge tone="warning" className="text-[10px] py-0">
                              待自启
                            </Badge>
                          )}
                        </div>
                      </td>
                      <td className="py-3 px-3 align-middle">
                        <AddressList addresses={addresses} />
                      </td>
                      <td className="py-3 px-3 align-middle font-mono text-xs text-ink-secondary whitespace-nowrap">
                        {local}
                      </td>
                      <td className="py-3 px-3 align-middle font-mono text-xs text-ink-muted whitespace-nowrap">
                        {todayBytes > 0 ? formatBytes(todayBytes) : '—'}
                      </td>
                      <td className="py-3 pl-3 pr-4 align-middle text-right whitespace-nowrap">
                        <div className="inline-flex items-center gap-1">
                          {pendingAutoStart && (
                            <Button
                              variant="secondary"
                              size="sm"
                              disabled={toggleMutation.isPending}
                              onClick={() => toggleMutation.mutate({ id: t.id, start: false })}
                              title="停止自动重试并取消重启自启"
                            >
                              <Square className="w-3 h-3 text-warning" />
                              <span>停止自启</span>
                            </Button>
                          )}
                          <Button
                            variant={running ? 'secondary' : 'primary'}
                            size="sm"
                            disabled={toggleMutation.isPending}
                            onClick={() => toggleMutation.mutate({ id: t.id, start: !running })}
                          >
                            {running ? <Square className="w-3 h-3" /> : <Play className="w-3 h-3" />}
                            <span>{running ? '停止' : '启动'}</span>
                          </Button>
                          {!t.isHidden && (
                            <Button
                              variant="ghost"
                              size="icon"
                              onClick={() => pinMutation.mutate({ id: t.id, isPinned: !t.isPinned })}
                              title={t.isPinned ? '取消置顶' : '置顶'}
                            >
                              {t.isPinned ? (
                                <PinOff className="w-3.5 h-3.5 text-accent" />
                              ) : (
                                <Pin className="w-3.5 h-3.5" />
                              )}
                            </Button>
                          )}
                          <Button
                            variant="ghost"
                            size="icon"
                            onClick={async () => {
                              if (!t.isHidden && (running || pendingAutoStart)) {
                                const ok = await confirm({
                                  title: '隐藏隧道',
                                  description: `隐藏「${t.name}」将同时停止该隧道在本机的运行并取消自启，不会影响远端及其他设备。确定继续吗？`,
                                  confirmText: '确认隐藏',
                                });
                                if (!ok) return;
                              }
                              hideMutation.mutate({ id: t.id, isHidden: !t.isHidden });
                            }}
                            title={t.isHidden ? '取消隐藏（恢复显示）' : '在本机隐藏'}
                          >
                            {t.isHidden ? (
                              <Eye className="w-3.5 h-3.5 text-accent" />
                            ) : (
                              <EyeOff className="w-3.5 h-3.5" />
                            )}
                          </Button>
                          <Button
                            variant="ghost"
                            size="icon"
                            onClick={() => navigate(`/runs?tunnelId=${t.id}`)}
                            title="查看日志"
                          >
                            <Terminal className="w-3.5 h-3.5" />
                          </Button>
                          <Button variant="ghost" size="icon" onClick={() => openEdit(t)} title="编辑">
                            <Pencil className="w-3.5 h-3.5" />
                          </Button>
                          {acc?.capabilities.supportsKick && (
                            <Button
                              variant="ghost"
                              size="icon"
                              onClick={() => kickMutation.mutate(t.id)}
                              title="强制下线"
                            >
                              <Zap className="w-3.5 h-3.5 text-warning" />
                            </Button>
                          )}
                          <Button
                            variant="ghost"
                            size="icon"
                            onClick={async () => {
                              const ok = await confirm({
                                title: '删除隧道',
                                description: `确定删除隧道「${t.name}」吗？若远端仍存在该隧道，也将同步停止并删除远端配置。`,
                                confirmText: '确认删除',
                              });
                              if (ok) deleteMutation.mutate(t.id);
                            }}
                            title="删除"
                          >
                            <Trash2 className="w-3.5 h-3.5 text-danger" />
                          </Button>
                        </div>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        </Card>
        </>
      )}

      {/* Floating Batch Action Bar */}
      {selectedIds.length > 0 && (
        <div className="fixed bottom-3 inset-x-3 sm:inset-x-auto sm:bottom-5 sm:left-1/2 sm:-translate-x-1/2 z-40 px-3.5 py-2.5 rounded-2xl bg-surface border border-line-strong shadow-2xl flex flex-wrap items-center justify-center gap-2">
          <span className="text-xs font-medium text-ink px-1">已选 {selectedIds.length} 条</span>
          <div className="h-4 w-px bg-line" />
          <Button size="sm" variant="secondary" disabled={batchMutation.isPending} onClick={() => batchMutation.mutate('start')}>
            <Play className="w-3 h-3 text-running" /> 批量启动
          </Button>
          <Button size="sm" variant="secondary" disabled={batchMutation.isPending} onClick={() => batchMutation.mutate('stop')}>
            <Square className="w-3 h-3 text-warning" /> 批量停止
          </Button>
          {statusFilter === 'hidden' ? (
            <Button size="sm" variant="secondary" disabled={batchMutation.isPending} onClick={() => batchMutation.mutate('unhide')}>
              <Eye className="w-3 h-3 text-accent" /> 批量恢复显示
            </Button>
          ) : (
            <Button size="sm" variant="secondary" disabled={batchMutation.isPending} onClick={() => batchMutation.mutate('hide')}>
              <EyeOff className="w-3 h-3" /> 批量隐藏
            </Button>
          )}
          <Button
            size="sm"
            variant="danger"
            disabled={batchMutation.isPending}
            onClick={async () => {
              const ok = await confirm({
                title: '批量删除隧道',
                description: `确定批量删除选中的 ${selectedIds.length} 条隧道吗？此操作不可撤销。`,
                confirmText: '确认删除',
              });
              if (ok) batchMutation.mutate('delete');
            }}
          >
            <Trash2 className="w-3 h-3" /> 删除
          </Button>
          <Button size="sm" variant="ghost" onClick={() => setSelectedIds([])}>
            取消
          </Button>
        </div>
      )}

      {/* Slide-over Editor Drawer */}
      <Drawer
        open={drawerOpen}
        onClose={() => setDrawerOpen(false)}
        title={editing ? `编辑隧道 · ${editing.name}` : '新建隧道'}
        description="修改后将同步至对应供应商，运行中的隧道会自动重启生效。"
        footer={
          <>
            <Button variant="ghost" onClick={() => setDrawerOpen(false)}>
              取消
            </Button>
            <Button
              variant="primary"
              disabled={saveMutation.isPending || !accountId || !name.trim()}
              onClick={() => saveMutation.mutate()}
            >
              {saveMutation.isPending ? '保存中...' : '保存隧道'}
            </Button>
          </>
        }
      >
        <div className="space-y-4">
          <Field label="所属供应商账号" required>
            <Select
              disabled={Boolean(editing)}
              value={accountId}
              onChange={(e) => {
                setAccountId(e.target.value);
                setNodeId('');
                setNodeName('');
              }}
            >
              {accounts.map((a) => (
                <option key={a.id} value={a.id}>
                  {a.displayName} ({providerLabel(a.providerType)})
                </option>
              ))}
            </Select>
          </Field>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <Field label="隧道名称" required>
              <Input value={name} onChange={(e) => setName(e.target.value)} placeholder="例如：Home-SSH" />
            </Field>
            <Field label="协议类型" required>
              <Select value={type} onChange={(e) => setType(e.target.value)}>
                {protocols.map((p) => (
                  <option key={p} value={p}>
                    {p.toUpperCase()}
                  </option>
                ))}
              </Select>
            </Field>
          </div>

          {!editing && (
            <Field label="远端节点" required>
              <div className="flex items-center gap-2">
                <Input readOnly value={nodeName || (nodeId ? `节点 #${nodeId}` : '')} placeholder="点击右侧选择节点" />
                <Button variant="secondary" onClick={openNodeModal} disabled={!accountId}>
                  <Server className="w-3.5 h-3.5" />
                  <span>选择节点</span>
                </Button>
              </div>
            </Field>
          )}

          <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
            <div className="sm:col-span-2">
              <Field label="本地目标地址" required>
                <Input
                  list="frpm-local-addr-list"
                  value={localAddress}
                  onChange={(e) => setLocalAddress(e.target.value)}
                  placeholder="127.0.0.1"
                />
                <datalist id="frpm-local-addr-list">
                  {localAddresses.map((addr) => (
                    <option key={addr} value={addr} />
                  ))}
                  <option value="host.docker.internal" />
                </datalist>
              </Field>
            </div>
            <Field label="本地端口" required>
              <Input
                type="number"
                min={1}
                max={65535}
                value={localPort}
                onChange={(e) => setLocalPort(e.target.value)}
                placeholder="8080"
              />
            </Field>
          </div>

          <div className="flex items-center gap-2">
            <Button
              variant="secondary"
              size="sm"
              disabled={!localAddress.trim() || !localPort || probeMutation.isPending}
              onClick={() => probeMutation.mutate()}
            >
              <Wifi className="w-3.5 h-3.5" />
              <span>{probeMutation.isPending ? '探测中...' : '测试本地连通性'}</span>
            </Button>
            {probeResult && (
              <span className={`text-xs ${probeResult.reachable ? 'text-running' : 'text-warning'}`}>
                {probeResult.message}
              </span>
            )}
          </div>

          {isDomainType ? (
            <Field label="绑定域名" hint="请填写纯域名，不含 http:// 或路径" required>
              <Input
                value={customDomain}
                onChange={(e) => setCustomDomain(e.target.value)}
                placeholder="app.example.com"
              />
            </Field>
          ) : (
            <Field label="远程端口" hint="留空或填 0 由供应商自动分配">
              <Input
                type="number"
                min={0}
                max={65535}
                value={remotePort}
                onChange={(e) => setRemotePort(e.target.value)}
                placeholder="自动分配"
              />
            </Field>
          )}

          <Field label="备注">
            <Input value={remark} onChange={(e) => setRemark(e.target.value)} placeholder="可选备注信息" />
          </Field>
        </div>
      </Drawer>

      {/* Node Selector Modal */}
      <Modal
        open={nodeModalOpen}
        onClose={() => setNodeModalOpen(false)}
        title="选择远端节点"
        description={`共 ${nodes.length} 个节点，当前匹配 ${filteredNodes.length} 个（默认按外层所选协议 ${type.toUpperCase()} 筛选）`}
        maxWidth="max-w-3xl"
      >
        <div className="space-y-4">
          <div className="flex flex-col sm:flex-row gap-2.5">
            <div className="relative flex-1">
              <Search className="w-4 h-4 text-ink-muted absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none" />
              <Input
                value={nodeSearch}
                onChange={(e) => setNodeSearch(e.target.value)}
                placeholder="搜索节点名称、地址、协议或备注..."
                className="pl-9"
              />
            </div>

            <Select
              value={nodeProtocolFilter}
              onChange={(e) => setNodeProtocolFilter(e.target.value)}
              className="sm:w-40"
              aria-label="按支持协议筛选"
            >
              <option value="all">全部协议</option>
              {nodeProtocolOptions.map((p) => (
                <option key={p} value={p}>
                  仅支持 {p.toUpperCase()}
                </option>
              ))}
            </Select>

            <label className="inline-flex items-center gap-2 px-3 h-9 rounded-lg border border-line bg-surface text-xs text-ink-secondary cursor-pointer select-none shrink-0">
              <input
                type="checkbox"
                checked={onlyOnlineNodes}
                onChange={(e) => setOnlyOnlineNodes(e.target.checked)}
                className="rounded border-line accent-accent"
              />
              <span>仅在线</span>
            </label>
          </div>

          <div className="flex items-center gap-1.5 flex-wrap">
            {regions.map((r) => (
              <button
                key={r}
                type="button"
                onClick={() => setNodeRegion(r)}
                className={`px-2.5 py-1 rounded-md text-xs border transition-colors cursor-pointer ${
                  nodeRegion === r
                    ? 'bg-accent/10 border-accent/40 text-accent font-medium'
                    : 'bg-surface border-line text-ink-secondary hover:bg-subtle'
                }`}
              >
                {regionGroupLabel(r)}
              </button>
            ))}
          </div>

          {nodesLoading ? (
            <div className="py-12 text-center text-xs text-ink-muted">正在加载节点列表...</div>
          ) : filteredNodes.length === 0 ? (
            <div className="py-12 text-center space-y-2">
              <div className="text-xs text-ink-muted">没有符合当前筛选条件的节点</div>
              {nodeProtocolFilter !== 'all' && (
                <Button variant="secondary" size="sm" onClick={() => setNodeProtocolFilter('all')}>
                  查看全部协议节点
                </Button>
              )}
            </div>
          ) : (
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3 max-h-[52vh] overflow-y-auto pr-1">
              {filteredNodes.map((n: ProviderNodeModel) => {
                const selected = n.id === nodeId;
                const nodeProtocols = parseNodeProtocols(n.allowedTypes);
                const load = n.loadPercent;
                const loadColor =
                  load == null
                    ? ''
                    : load < 50
                      ? 'bg-running'
                      : load < 80
                        ? 'bg-warning'
                        : 'bg-danger';
                return (
                  <button
                    key={n.id}
                    type="button"
                    disabled={!n.available}
                    onClick={() => {
                      setNodeId(n.id);
                      setNodeName(n.name);
                      setNodeModalOpen(false);
                    }}
                    className={`p-3.5 rounded-xl border text-left transition-colors cursor-pointer disabled:opacity-45 disabled:cursor-not-allowed flex flex-col gap-2 ${
                      selected
                        ? 'border-accent bg-accent/5 ring-1 ring-accent/30'
                        : 'border-line bg-surface hover:border-line-strong hover:bg-subtle/40'
                    }`}
                  >
                    {/* Title + Online + Selected */}
                    <div className="flex items-start justify-between gap-2">
                      <div className="min-w-0">
                        <div className="flex items-center gap-1.5">
                          <StatusDot tone={n.isOnline ? 'running' : 'danger'} />
                          <span className="text-sm font-semibold text-ink truncate">{n.name}</span>
                        </div>
                        <div className="text-[11px] font-mono text-ink-muted truncate mt-0.5">
                          {n.address || `#${n.id}`}
                          {n.portRange ? ` · 端口 ${n.portRange}` : ''}
                        </div>
                      </div>
                      <div className="flex items-center gap-1 shrink-0">
                        {n.isVip && (
                          <Badge tone="warning" className="text-[10px] py-0 font-semibold">
                            VIP
                          </Badge>
                        )}
                        {selected && <CheckCircle2 className="w-4 h-4 text-accent" />}
                      </div>
                    </div>

                    {/* Load bar */}
                    {load != null && (
                      <div className="flex items-center gap-2">
                        <span className="text-[11px] text-ink-muted shrink-0">负载 {load}%</span>
                        <div className="flex-1 h-1.5 rounded-full bg-subtle overflow-hidden">
                          <div className={`h-full rounded-full ${loadColor}`} style={{ width: `${Math.min(100, load)}%` }} />
                        </div>
                      </div>
                    )}

                    {/* Protocols + Meta Badges in one compact row */}
                    {(nodeProtocols.length > 0 ||
                      !n.isOnline ||
                      !n.available ||
                      n.bandwidth ||
                      (n.trafficRatio != null && n.trafficRatio !== 1) ||
                      n.needKyc ||
                      n.needBeian) && (
                      <div className="flex items-center gap-1.5 flex-wrap">
                        {nodeProtocols.map((p) => {
                          const isMatched =
                            nodeProtocolFilter !== 'all' &&
                            (p === nodeProtocolFilter ||
                              (nodeProtocolFilter === 'tcp+udp' && (p === 'tcp' || p === 'udp')));
                          return (
                            <span
                              key={p}
                              className={`px-1.5 py-0.5 rounded text-[10px] font-mono uppercase border leading-none ${
                                isMatched
                                  ? 'bg-accent/15 border-accent/40 text-accent font-semibold'
                                  : 'bg-subtle border-line text-ink-secondary'
                              }`}
                            >
                              {p}
                            </span>
                          );
                        })}

                        {nodeProtocols.length > 0 &&
                          (!n.isOnline ||
                            !n.available ||
                            n.bandwidth ||
                            (n.trafficRatio != null && n.trafficRatio !== 1) ||
                            n.needKyc ||
                            n.needBeian) && <span className="h-3.5 w-px bg-line mx-0.5 shrink-0" />}

                        {!n.isOnline && <Badge tone="danger" className="text-[10px] py-0">离线</Badge>}
                        {!n.available && <Badge tone="danger" className="text-[10px] py-0">不可用</Badge>}
                        {n.bandwidth && <Badge className="text-[10px] py-0">{n.bandwidth}</Badge>}
                        {n.trafficRatio != null && n.trafficRatio !== 1 && (
                          <Badge className="text-[10px] py-0">{n.trafficRatio}x 倍率</Badge>
                        )}
                        {n.needKyc && <Badge tone="warning" className="text-[10px] py-0">需实名</Badge>}
                        {n.needBeian && <Badge tone="warning" className="text-[10px] py-0">需备案</Badge>}
                      </div>
                    )}

                    {/* Description */}
                    {n.description && (
                      <p className="text-[11px] text-ink-muted line-clamp-2 leading-relaxed" title={n.description}>
                        {n.description}
                      </p>
                    )}
                  </button>
                );
              })}
            </div>
          )}
        </div>
      </Modal>
    </div>
  );
}
