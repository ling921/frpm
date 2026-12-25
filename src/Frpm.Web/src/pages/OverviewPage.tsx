import React from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Activity,
  AlertTriangle,
  ArrowDownLeft,
  ArrowRight,
  ArrowUpRight,
  CheckCircle2,
  Cloud,
  Copy,
  Cpu,
  Package,
  Play,
  Plus,
  RefreshCw,
  Server,
  Square,
  Terminal,
  Waypoints,
} from 'lucide-react';
import { toast } from 'sonner';
import { api } from '@/api/client';
import { Badge, Button, Card, StatusDot } from '@/components/ui/primitives';
import { AddressList } from '@/components/ui/AddressList';
import {
  formatBandwidth,
  formatBytes,
  formatRelativeTime,
  formatUptime,
  isTunnelFailed,
  isTunnelRunning,
  providerLabel,
  runtimeStateInfo,
  tunnelPublicAddresses,
} from '@/lib/format';

export function OverviewPage() {
  const navigate = useNavigate();
  const queryClient = useQueryClient();

  const { data: overview, isLoading, isFetching } = useQuery({
    queryKey: ['overview'],
    queryFn: api.dashboard.overview,
    refetchInterval: 5000,
  });

  const invalidateAll = () => {
    queryClient.invalidateQueries({ queryKey: ['overview'] });
    queryClient.invalidateQueries({ queryKey: ['tunnels'] });
    queryClient.invalidateQueries({ queryKey: ['providers'] });
  };

  const syncAllMutation = useMutation({
    mutationFn: api.settings.syncNow,
    onSuccess: () => {
      toast.success('已触发全量供应商同步');
      invalidateAll();
    },
    onError: (e: any) => toast.error(e?.message || '同步失败'),
  });

  const setAllRunningMutation = useMutation({
    mutationFn: (running: boolean) => api.tunnels.setAllRunning(running),
    onSuccess: (_, running) => {
      toast.success(running ? '已尝试启动全部隧道' : '已停止全部隧道');
      invalidateAll();
    },
    onError: (e: any) => toast.error(e?.message || '批量操作失败'),
  });

  const tunnelToggleMutation = useMutation({
    mutationFn: ({ id, start }: { id: string; start: boolean }) =>
      start ? api.tunnels.start(id) : api.tunnels.stop(id),
    onSuccess: (_, vars) => {
      toast.success(vars.start ? '已启动隧道' : '已停止隧道');
      invalidateAll();
    },
    onError: (e: any) => toast.error(e?.message || '隧道操作失败'),
  });

  const syncAccountMutation = useMutation({
    mutationFn: (id: string) => api.providers.sync(id),
    onSuccess: () => {
      toast.success('账号同步完成');
      invalidateAll();
    },
    onError: (e: any) => toast.error(e?.message || '账号同步失败'),
  });

  const copyAddress = async (addr: string) => {
    try {
      await navigator.clipboard.writeText(addr);
      toast.success(`已复制 ${addr}`);
    } catch {
      toast.error('复制失败');
    }
  };

  if (isLoading || !overview) {
    return (
      <div className="space-y-6 animate-pulse">
        <div className="h-8 w-48 bg-subtle rounded-lg" />
        <div className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-4">
          {[1, 2, 3, 4].map((i) => (
            <div key={i} className="h-28 bg-surface border border-line rounded-xl" />
          ))}
        </div>
        <div className="grid grid-cols-1 lg:grid-cols-12 gap-5">
          <div className="lg:col-span-8 h-72 bg-surface border border-line rounded-xl" />
          <div className="lg:col-span-4 h-72 bg-surface border border-line rounded-xl" />
        </div>
      </div>
    );
  }

  const { summary, attentionTunnels, activeTunnels, accounts, recentRuns, cliReadiness, systemSettings } = overview;
  const issueCount = summary.failedCount + summary.remoteMissingCount;
  const todayTotal = overview.todayTrafficInBytes + overview.todayTrafficOutBytes;
  const readyCliCount = cliReadiness.filter((c) => c.hasActiveCli).length;
  const runningPercent = summary.tunnelCount > 0 ? Math.round((summary.runningCount / summary.tunnelCount) * 100) : 0;

  const needsOnboarding = summary.accountCount === 0 || readyCliCount === 0 || summary.tunnelCount === 0;
  const onboardingSteps = [
    { done: summary.accountCount > 0, label: '添加供应商账号', to: '/providers' },
    { done: readyCliCount > 0, label: '安装并激活 frpc', to: '/cli' },
    { done: summary.tunnelCount > 0, label: '创建或同步隧道', to: '/tunnels' },
  ];

  const featuredTunnels = [...attentionTunnels, ...activeTunnels.filter((t) => !attentionTunnels.some((a) => a.id === t.id))].slice(0, 8);

  return (
    <div className="flex-1 flex flex-col gap-6">
      {/* Header */}
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
        <div>
          <h1 className="text-xl font-semibold tracking-tight text-ink">运行概览</h1>
          <p className="text-xs text-ink-muted mt-0.5">
            实时掌握隧道健康、今日流量、供应商配额与 CLI 运行环境
          </p>
        </div>
        <div className="flex items-center gap-2 flex-wrap">
          <Button
            variant="secondary"
            size="sm"
            onClick={() => syncAllMutation.mutate()}
            disabled={syncAllMutation.isPending}
          >
            <RefreshCw className={`w-3.5 h-3.5 ${isFetching || syncAllMutation.isPending ? 'animate-spin' : ''}`} />
            <span>同步全部</span>
          </Button>
          <Button
            variant="primary"
            size="sm"
            onClick={() => navigate('/tunnels?create=1')}
          >
            <Plus className="w-3.5 h-3.5" />
            <span>新建隧道</span>
          </Button>
        </div>
      </div>

      {/* Onboarding banner */}
      {needsOnboarding && (
        <Card className="p-4 border-accent/30 bg-accent/[0.03]">
          <div className="flex flex-col md:flex-row md:items-center justify-between gap-4">
            <div>
              <div className="text-sm font-semibold text-ink">快速开始使用 FRPM</div>
              <p className="text-xs text-ink-muted mt-0.5">按以下 3 个步骤即可完成内网穿透部署</p>
            </div>
            <div className="flex flex-wrap items-center gap-2">
              {onboardingSteps.map((step, idx) => (
                <Link
                  key={step.label}
                  to={step.to}
                  className={`inline-flex items-center gap-2 px-3 py-1.5 rounded-lg text-xs border transition-colors ${
                    step.done
                      ? 'bg-running/10 border-running/25 text-running'
                      : 'bg-surface border-line text-ink hover:border-accent/50'
                  }`}
                >
                  {step.done ? (
                    <CheckCircle2 className="w-3.5 h-3.5" />
                  ) : (
                    <span className="w-4 h-4 rounded-full bg-subtle border border-line text-[10px] font-semibold flex items-center justify-center">
                      {idx + 1}
                    </span>
                  )}
                  <span className="font-medium">{step.label}</span>
                  {!step.done && <ArrowRight className="w-3 h-3 text-ink-muted" />}
                </Link>
              ))}
            </div>
          </div>
        </Card>
      )}

      {/* 4 KPI Cards */}
      <div className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-4">
        <Card
          onClick={() => navigate('/tunnels')}
          className="p-4 hover:border-line-strong transition-colors cursor-pointer"
        >
          <div className="flex items-center justify-between text-xs text-ink-muted">
            <span>运行中隧道</span>
            <Activity className="w-4 h-4 text-running" />
          </div>
          <div className="mt-2 flex items-baseline gap-1.5">
            <span className="text-2xl font-semibold tracking-tight text-ink">{summary.runningCount}</span>
            <span className="text-xs text-ink-muted">/ {summary.tunnelCount} 条</span>
          </div>
          <div className="mt-3 h-1.5 w-full rounded-full bg-subtle overflow-hidden">
            <div
              className="h-full rounded-full bg-running transition-all"
              style={{ width: `${runningPercent}%` }}
            />
          </div>
        </Card>

        <Card className="p-4">
          <div className="flex items-center justify-between text-xs text-ink-muted">
            <span>今日总流量</span>
            <Waypoints className="w-4 h-4 text-accent" />
          </div>
          <div className="mt-2 text-2xl font-semibold tracking-tight text-ink">
            {formatBytes(todayTotal)}
          </div>
          <div className="mt-2.5 flex items-center gap-3 text-[11px] text-ink-muted">
            <span className="inline-flex items-center gap-0.5">
              <ArrowUpRight className="w-3 h-3 text-accent" />
              出 {formatBytes(overview.todayTrafficOutBytes)}
            </span>
            <span className="inline-flex items-center gap-0.5">
              <ArrowDownLeft className="w-3 h-3 text-running" />
              入 {formatBytes(overview.todayTrafficInBytes)}
            </span>
          </div>
        </Card>

        <Card
          onClick={() => navigate(issueCount > 0 ? '/tunnels?status=issue' : '/tunnels')}
          className={`p-4 hover:border-line-strong transition-colors cursor-pointer ${
            issueCount > 0 ? 'border-danger/35' : ''
          }`}
        >
          <div className="flex items-center justify-between text-xs text-ink-muted">
            <span>异常与待关注</span>
            <AlertTriangle className={`w-4 h-4 ${issueCount > 0 ? 'text-danger' : 'text-ink-muted'}`} />
          </div>
          <div className={`mt-2 text-2xl font-semibold tracking-tight ${issueCount > 0 ? 'text-danger' : 'text-ink'}`}>
            {issueCount}
          </div>
          <div className="mt-2.5 text-[11px] text-ink-muted">
            {issueCount > 0
              ? `启动失败 ${summary.failedCount} · 远端缺失 ${summary.remoteMissingCount}`
              : '所有隧道状态正常'}
          </div>
        </Card>

        <Card
          onClick={() => navigate('/cli')}
          className="p-4 hover:border-line-strong transition-colors cursor-pointer"
        >
          <div className="flex items-center justify-between text-xs text-ink-muted">
            <span>供应商与 CLI 就绪</span>
            <Package className="w-4 h-4 text-ink-secondary" />
          </div>
          <div className="mt-2 flex items-baseline gap-1.5">
            <span className="text-2xl font-semibold tracking-tight text-ink">{readyCliCount}</span>
            <span className="text-xs text-ink-muted">/ {cliReadiness.length || summary.accountCount} 已就绪</span>
          </div>
          <div className="mt-2.5 text-[11px] text-ink-muted">
            {summary.accountCount} 个供应商账号 · {systemSettings.operatingSystem || 'Host'}/{systemSettings.architecture || 'arch'}
          </div>
        </Card>
      </div>

      {/* Main row: Active & Attention Tunnels (8) + Provider Quotas (4) */}
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-5">
        <Card className="lg:col-span-8 flex flex-col">
          <div className="px-5 py-3.5 border-b border-line flex items-center justify-between gap-2">
            <div>
              <h2 className="text-sm font-semibold text-ink">活跃与异常隧道</h2>
              <p className="text-[11px] text-ink-muted mt-0.5">异常隧道置顶显示，可直接复制地址、启停或查看日志</p>
            </div>
            <Link to="/tunnels" className="text-xs text-accent hover:underline inline-flex items-center gap-1">
              <span>全部隧道</span>
              <ArrowRight className="w-3.5 h-3.5" />
            </Link>
          </div>

          {featuredTunnels.length === 0 ? (
            <div className="p-10 text-center text-xs text-ink-muted">
              当前没有正在运行或异常的隧道。前往「隧道」页面启动或创建隧道。
            </div>
          ) : (
            <div className="divide-y divide-line">
              {featuredTunnels.map((tunnel) => {
                const state = runtimeStateInfo(tunnel.runtimeState);
                const running = isTunnelRunning(tunnel.runtimeState);
                const failed = isTunnelFailed(tunnel.runtimeState);
                const addresses = tunnelPublicAddresses(tunnel);
                const todayBytes = (tunnel.todayTrafficInBytes || 0) + (tunnel.todayTrafficOutBytes || 0);
                return (
                  <div
                    key={tunnel.id}
                    className="px-5 py-3 flex flex-col sm:flex-row sm:items-center justify-between gap-3 hover:bg-subtle/50 transition-colors"
                  >
                    <div className="min-w-0 flex-1 space-y-1">
                      <div className="flex items-center gap-2 flex-wrap">
                        <StatusDot tone={state.tone} pulse={running} />
                        <span className="text-sm font-medium text-ink truncate">{tunnel.name}</span>
                        <Badge tone="neutral" className="uppercase font-mono text-[10px] py-0">
                          {tunnel.type}
                        </Badge>
                        <span className="text-[11px] text-ink-muted">{providerLabel(tunnel.providerType)}</span>
                      </div>
                      <div className="flex items-center gap-3 text-xs text-ink-muted flex-wrap">
                        <AddressList addresses={addresses} maxInline={2} />
                        {todayBytes > 0 && (
                          <span className="text-[11px]">今日 {formatBytes(todayBytes)}</span>
                        )}
                      </div>
                      {failed && tunnel.runtimeMessage && (
                        <div className="text-[11px] text-danger truncate">{tunnel.runtimeMessage}</div>
                      )}
                    </div>

                    <div className="flex items-center gap-1.5 shrink-0">
                      <Button
                        variant="ghost"
                        size="sm"
                        onClick={() => navigate(`/runs?tunnelId=${tunnel.id}`)}
                      >
                        <Terminal className="w-3.5 h-3.5" />
                        <span>日志</span>
                      </Button>
                      <Button
                        variant={running ? 'secondary' : 'primary'}
                        size="sm"
                        disabled={tunnelToggleMutation.isPending}
                        onClick={() => tunnelToggleMutation.mutate({ id: tunnel.id, start: !running })}
                      >
                        {running ? <Square className="w-3 h-3" /> : <Play className="w-3 h-3" />}
                        <span>{running ? '停止' : failed ? '重试' : '启动'}</span>
                      </Button>
                    </div>
                  </div>
                );
              })}
            </div>
          )}
        </Card>

        {/* Provider Quotas & Sync Health */}
        <Card className="lg:col-span-4 flex flex-col">
          <div className="px-5 py-3.5 border-b border-line flex items-center justify-between gap-2">
            <div>
              <h2 className="text-sm font-semibold text-ink">供应商配额与同步</h2>
              <p className="text-[11px] text-ink-muted mt-0.5">{accounts.length} 个已配置账号</p>
            </div>
            <Link to="/providers" className="text-xs text-accent hover:underline inline-flex items-center gap-1">
              <span>管理</span>
              <ArrowRight className="w-3.5 h-3.5" />
            </Link>
          </div>

          {accounts.length === 0 ? (
            <div className="p-8 text-center space-y-2">
              <Cloud className="w-7 h-7 text-ink-muted mx-auto" />
              <div className="text-xs text-ink-muted">尚未添加供应商账号</div>
              <Button variant="secondary" size="sm" onClick={() => navigate('/providers')}>
                添加账号
              </Button>
            </div>
          ) : (
            <div className="divide-y divide-line">
              {accounts.map((acc) => {
                const hasQuota = acc.trafficLimitBytes != null && acc.trafficLimitBytes > 0;
                const used = acc.trafficUsedBytes ?? 0;
                const pct = hasQuota ? Math.min(100, Math.round((used / acc.trafficLimitBytes!) * 100)) : 0;
                return (
                  <div key={acc.id} className="p-4 space-y-2">
                    <div className="flex items-start justify-between gap-2">
                      <div className="min-w-0">
                        <div className="flex items-center gap-1.5">
                          <StatusDot
                            tone={
                              acc.lastSyncSucceeded === false
                                ? 'danger'
                                : acc.enabled
                                  ? 'running'
                                  : 'neutral'
                            }
                          />
                          <span className="text-sm font-medium text-ink truncate">{acc.displayName}</span>
                          {acc.userRole && (
                            <Badge tone="neutral" className="text-[10px] py-0">
                              {acc.userRole}
                            </Badge>
                          )}
                        </div>
                        <div className="text-[11px] text-ink-muted mt-0.5">
                          {providerLabel(acc.providerType)} · {acc.tunnelCount} 条隧道 · 同步于 {formatRelativeTime(acc.lastSyncAt)}
                        </div>
                      </div>
                      <Button
                        variant="ghost"
                        size="icon"
                        onClick={() => syncAccountMutation.mutate(acc.id)}
                        disabled={syncAccountMutation.isPending}
                        title="同步此账号"
                      >
                        <RefreshCw className="w-3.5 h-3.5" />
                      </Button>
                    </div>

                    {hasQuota && (
                      <div className="space-y-1">
                        <div className="flex items-center justify-between text-[11px] text-ink-muted">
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

                    {acc.bandwidthLimitBytes != null && acc.bandwidthLimitBytes > 0 && (
                      <div className="text-[11px] text-ink-muted">
                        带宽上限：{formatBandwidth(acc.bandwidthLimitBytes)}
                      </div>
                    )}
                    {acc.lastSyncSucceeded === false && acc.lastSyncMessage && (
                      <div className="text-[11px] text-danger truncate">{acc.lastSyncMessage}</div>
                    )}
                  </div>
                );
              })}
            </div>
          )}
        </Card>
      </div>

      {/* Bottom row: Recent Runs (7) + Environment & Quick Actions (5) */}
      <div className="flex-1 grid grid-cols-1 lg:grid-cols-12 gap-5">
        <Card className="lg:col-span-7 flex flex-col">
          <div className="px-5 py-3.5 border-b border-line flex items-center justify-between">
            <h2 className="text-sm font-semibold text-ink">近期运行动态</h2>
            <Link to="/runs" className="text-xs text-accent hover:underline inline-flex items-center gap-1">
              <span>日志工作台</span>
              <ArrowRight className="w-3.5 h-3.5" />
            </Link>
          </div>
          {recentRuns.length === 0 ? (
            <div className="p-8 text-center text-xs text-ink-muted">暂无运行历史记录</div>
          ) : (
            <div className="divide-y divide-line">
              {recentRuns.slice(0, 6).map((run) => {
                const isLive = !run.endedAt;
                const isError = run.exitCode != null && run.exitCode !== 0;
                return (
                  <button
                    key={run.id}
                    type="button"
                    onClick={() => navigate(`/runs?runId=${run.id}`)}
                    className="w-full px-5 py-2.5 flex items-center justify-between gap-3 text-left hover:bg-subtle/50 transition-colors cursor-pointer"
                  >
                    <div className="flex items-center gap-2.5 min-w-0">
                      <StatusDot tone={isLive ? 'running' : isError ? 'danger' : 'neutral'} pulse={isLive} />
                      <div className="min-w-0">
                        <div className="text-xs font-medium text-ink truncate">
                          {run.tunnelName}
                          <span className="ml-2 font-mono text-[11px] text-ink-muted">v{run.cliVersion}</span>
                        </div>
                        {run.summary && (
                          <div className="text-[11px] text-ink-muted truncate mt-0.5">{run.summary}</div>
                        )}
                      </div>
                    </div>
                    <div className="text-right shrink-0">
                      <Badge tone={isLive ? 'running' : isError ? 'danger' : 'neutral'} className="text-[10px]">
                        {isLive ? '运行中' : isError ? `退出 ${run.exitCode}` : '已结束'}
                      </Badge>
                      <div className="text-[10px] text-ink-muted mt-0.5">{formatRelativeTime(run.startedAt)}</div>
                    </div>
                  </button>
                );
              })}
            </div>
          )}
        </Card>

        <Card className="lg:col-span-5 flex flex-col justify-between">
          <div>
            <div className="px-5 py-3.5 border-b border-line flex items-center justify-between">
              <h2 className="text-sm font-semibold text-ink">运行环境与快捷操作</h2>
              <span className="text-[11px] font-mono text-ink-muted">v{systemSettings.applicationVersion || '1.0'}</span>
            </div>

            <div className="p-5 space-y-4">
              <div className="grid grid-cols-2 gap-3 text-xs">
                <div className="p-2.5 rounded-lg bg-subtle/60 border border-line/60">
                  <div className="text-[11px] text-ink-muted flex items-center gap-1">
                    <Server className="w-3 h-3" /> 宿主机平台
                  </div>
                  <div className="font-medium text-ink mt-1 truncate">
                    {systemSettings.operatingSystem || 'Unknown'} / {systemSettings.architecture || 'Unknown'}
                  </div>
                </div>
                <div className="p-2.5 rounded-lg bg-subtle/60 border border-line/60">
                  <div className="text-[11px] text-ink-muted flex items-center gap-1">
                    <Cpu className="w-3 h-3" /> 运行时长
                  </div>
                  <div className="font-medium text-ink mt-1">{formatUptime(systemSettings.uptimeSeconds)}</div>
                </div>
              </div>

              {cliReadiness.length > 0 && (
                <div className="space-y-1.5">
                  <div className="text-[11px] font-medium text-ink-muted">CLI 激活状态</div>
                  <div className="flex flex-wrap gap-1.5">
                    {cliReadiness.map((item) => (
                      <Link key={String(item.providerType)} to="/cli">
                        <Badge tone={item.hasActiveCli ? 'running' : 'warning'}>
                          <span>{item.providerLabel}</span>
                          <span className="font-mono">
                            {item.hasActiveCli ? item.activeVersion : '未安装'}
                          </span>
                        </Badge>
                      </Link>
                    ))}
                  </div>
                </div>
              )}
            </div>
          </div>

          <div className="px-5 py-3.5 border-t border-line bg-subtle/40 flex items-center gap-2 flex-wrap">
            <Button
              variant="secondary"
              size="sm"
              disabled={setAllRunningMutation.isPending}
              onClick={() => setAllRunningMutation.mutate(true)}
            >
              <Play className="w-3.5 h-3.5 text-running" />
              <span>启动全部</span>
            </Button>
            <Button
              variant="secondary"
              size="sm"
              disabled={setAllRunningMutation.isPending}
              onClick={() => setAllRunningMutation.mutate(false)}
            >
              <Square className="w-3.5 h-3.5 text-danger" />
              <span>停止全部</span>
            </Button>
            <Button variant="ghost" size="sm" className="ml-auto" onClick={() => navigate('/settings')}>
              系统设置
            </Button>
          </div>
        </Card>
      </div>
    </div>
  );
}
