import React, { useEffect, useMemo, useRef, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Copy,
  Download,
  RefreshCw,
  Search,
  Terminal,
  Trash2,
} from 'lucide-react';
import { toast } from 'sonner';
import { api } from '@/api/client';
import { useConfirm } from '@/context/ConfirmContext';
import { Badge, Button, Card, EmptyState, Input, Select, StatusDot } from '@/components/ui/primitives';
import { formatDateTime } from '@/lib/format';

export function RunsPage() {
  const [searchParams] = useSearchParams();
  const queryClient = useQueryClient();
  const confirm = useConfirm();

  const [tunnelFilter, setTunnelFilter] = useState(searchParams.get('tunnelId') || '');
  const [selectedRunId, setSelectedRunId] = useState<string>(searchParams.get('runId') || '');
  const [logFilter, setLogFilter] = useState('');
  const [autoScroll, setAutoScroll] = useState(true);
  const [lines, setLines] = useState<string[]>([]);
  const cursorRef = useRef<number>(0);
  const terminalRef = useRef<HTMLDivElement>(null);

  const { data: tunnels = [] } = useQuery({
    queryKey: ['tunnels'],
    queryFn: api.tunnels.list,
  });

  const { data: runs = [], isLoading, refetch } = useQuery({
    queryKey: ['runs', tunnelFilter],
    queryFn: () => api.tunnels.runs(tunnelFilter || undefined),
    refetchInterval: 5000,
  });

  useEffect(() => {
    if (runs.length > 0 && (!selectedRunId || !runs.some((r) => r.id === selectedRunId))) {
      setSelectedRunId(runs[0].id);
    }
  }, [runs, selectedRunId]);

  // Incremental log polling
  useEffect(() => {
    if (!selectedRunId) {
      setLines([]);
      cursorRef.current = 0;
      return;
    }

    let cancelled = false;
    setLines([]);
    cursorRef.current = 0;

    const poll = async () => {
      try {
        const res = await api.logs.tail(selectedRunId, cursorRef.current, 400);
        if (cancelled) return;
        cursorRef.current = res.nextCursor;
        if (res.lines.length > 0) {
          setLines((prev) => [...prev, ...res.lines].slice(-3000));
        }
      } catch {
        // ignore transient poll errors
      }
    };

    poll();
    const timer = window.setInterval(poll, 1500);
    return () => {
      cancelled = true;
      window.clearInterval(timer);
    };
  }, [selectedRunId]);

  useEffect(() => {
    if (autoScroll && terminalRef.current) {
      terminalRef.current.scrollTop = terminalRef.current.scrollHeight;
    }
  }, [lines, autoScroll]);

  const cleanupMutation = useMutation({
    mutationFn: () => api.logs.cleanup(selectedRunId ? [selectedRunId] : [], tunnelFilter || undefined),
    onSuccess: (res) => {
      toast.success(`已清理 ${res.deletedCount} 个历史日志文件`);
      queryClient.invalidateQueries({ queryKey: ['runs'] });
    },
    onError: (e: any) => toast.error(e?.message || '清理日志失败'),
  });

  const selectedRun = runs.find((r) => r.id === selectedRunId) ?? null;
  const selectedTunnelName = tunnelFilter
    ? tunnels.find((t) => t.id === tunnelFilter)?.name
    : undefined;

  const visibleLines = useMemo(() => {
    const q = logFilter.trim().toLowerCase();
    if (!q) return lines;
    return lines.filter((line) => line.toLowerCase().includes(q));
  }, [lines, logFilter]);

  return (
    <div className="flex-1 min-h-0 flex flex-col gap-4">
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 shrink-0">
        <div>
          <h1 className="text-xl font-semibold tracking-tight text-ink">运行日志</h1>
          <p className="text-xs text-ink-muted mt-0.5">实时追踪 frpc 进程输出、退出码与失败诊断信息</p>
        </div>
        <div className="flex items-center gap-2 flex-wrap">
          <Select
            value={tunnelFilter}
            onChange={(e) => setTunnelFilter(e.target.value)}
            className="w-full sm:w-48"
          >
            <option value="">全部隧道</option>
            {tunnels.map((t) => (
              <option key={t.id} value={t.id}>
                {t.name}
              </option>
            ))}
          </Select>
          <Button variant="secondary" size="sm" onClick={() => refetch()}>
            <RefreshCw className="w-3.5 h-3.5" />
            <span>刷新</span>
          </Button>
          <Button
            variant="secondary"
            size="sm"
            disabled={cleanupMutation.isPending}
            onClick={async () => {
              const ok = await confirm({
                title: '清理历史日志',
                description: selectedTunnelName
                  ? `确定清理隧道「${selectedTunnelName}」已结束的历史日志文件吗？当前正在查看和运行中的日志将被保留。`
                  : '确定清理全部隧道已结束的历史日志文件吗？当前正在查看和运行中的日志将被保留。',
                confirmText: '开始清理',
              });
              if (ok) cleanupMutation.mutate();
            }}
          >
            <Trash2 className="w-3.5 h-3.5" />
            <span>清理旧日志</span>
          </Button>
        </div>
      </div>

      {isLoading ? (
        <Card className="h-[68vh] animate-pulse bg-surface" />
      ) : runs.length === 0 ? (
        <EmptyState
          icon={<Terminal className="w-5 h-5" />}
          title="暂无运行记录"
          description="启动任意隧道后，这里将实时展示 frpc 进程日志与运行历史。"
        />
      ) : (
        <div className="flex-1 min-h-0 grid grid-cols-1 lg:grid-cols-12 gap-4">
          {/* Left: Runs List */}
          <Card className="lg:col-span-4 flex flex-col min-h-0 max-h-56 lg:max-h-none overflow-hidden">
            <div className="px-4 py-2.5 border-b border-line text-xs font-medium text-ink-muted flex items-center justify-between">
              <span>运行历史 ({runs.length})</span>
            </div>
            <div className="flex-1 overflow-y-auto divide-y divide-line">
              {runs.map((run) => {
                const isLive = !run.endedAt;
                const isError = run.exitCode != null && run.exitCode !== 0;
                const active = run.id === selectedRunId;
                return (
                  <button
                    key={run.id}
                    type="button"
                    onClick={() => setSelectedRunId(run.id)}
                    className={`w-full px-4 py-3 text-left transition-colors cursor-pointer ${
                      active ? 'bg-accent/10' : 'hover:bg-subtle/60'
                    }`}
                  >
                    <div className="flex items-center justify-between gap-2">
                      <div className="flex items-center gap-2 min-w-0">
                        <StatusDot tone={isLive ? 'running' : isError ? 'danger' : 'neutral'} pulse={isLive} />
                        <span className="text-sm font-medium text-ink truncate">{run.tunnelName}</span>
                      </div>
                      <Badge tone={isLive ? 'running' : isError ? 'danger' : 'neutral'} className="text-[10px] py-0 shrink-0">
                        {isLive ? '运行中' : isError ? `退出 ${run.exitCode}` : '已结束'}
                      </Badge>
                    </div>
                    <div className="text-[11px] text-ink-muted mt-1 flex items-center justify-between">
                      <span className="font-mono">v{run.cliVersion}</span>
                      <span>{formatDateTime(run.startedAt)}</span>
                    </div>
                    {run.summary && (
                      <div className="text-[11px] text-ink-secondary truncate mt-1">{run.summary}</div>
                    )}
                  </button>
                );
              })}
            </div>
          </Card>

          {/* Right: Live Log Terminal */}
          <Card className="lg:col-span-8 flex flex-col min-h-[55vh] lg:min-h-0 overflow-hidden bg-[#0c0c0e] border-line text-zinc-200">
            <div className="px-4 py-2.5 border-b border-zinc-800 flex flex-wrap items-center justify-between gap-2 bg-[#111114]">
              <div className="flex items-center gap-2 min-w-0">
                <Terminal className="w-4 h-4 text-zinc-400 shrink-0" />
                <span className="text-xs font-medium text-zinc-100 truncate">
                  {selectedRun ? `${selectedRun.tunnelName} · v${selectedRun.cliVersion}` : '未选择记录'}
                </span>
                {selectedRun?.processId && (
                  <span className="text-[11px] font-mono text-zinc-500">PID {selectedRun.processId}</span>
                )}
              </div>

              <div className="flex items-center gap-2 flex-wrap">
                <div className="relative">
                  <Search className="w-3.5 h-3.5 text-zinc-500 absolute left-2.5 top-1/2 -translate-y-1/2" />
                  <input
                    value={logFilter}
                    onChange={(e) => setLogFilter(e.target.value)}
                    placeholder="过滤日志..."
                    className="h-7 w-32 sm:w-40 pl-7 pr-2.5 rounded-md bg-zinc-900 border border-zinc-800 text-xs text-zinc-200 placeholder:text-zinc-500 focus:outline-none focus:border-zinc-600"
                  />
                </div>

                <label className="flex items-center gap-1.5 text-[11px] text-zinc-400 cursor-pointer select-none">
                  <input
                    type="checkbox"
                    checked={autoScroll}
                    onChange={(e) => setAutoScroll(e.target.checked)}
                    className="accent-indigo-500"
                  />
                  <span>自动滚动</span>
                </label>

                <button
                  type="button"
                  onClick={async () => {
                    await navigator.clipboard.writeText(visibleLines.join('\n'));
                    toast.success('已复制日志内容');
                  }}
                  className="p-1.5 rounded-md hover:bg-zinc-800 text-zinc-400 hover:text-zinc-100 cursor-pointer"
                  title="复制日志"
                >
                  <Copy className="w-3.5 h-3.5" />
                </button>

                {selectedRun && (
                  <a
                    href={api.logs.exportUrl(selectedRun.id)}
                    download
                    className="p-1.5 rounded-md hover:bg-zinc-800 text-zinc-400 hover:text-zinc-100"
                    title="导出日志文件"
                  >
                    <Download className="w-3.5 h-3.5" />
                  </a>
                )}
              </div>
            </div>

            <div
              ref={terminalRef}
              className="flex-1 overflow-y-auto p-4 font-mono text-xs leading-relaxed space-y-0.5 select-text"
            >
              {visibleLines.length === 0 ? (
                <div className="text-zinc-500 py-8 text-center">暂无日志输出</div>
              ) : (
                visibleLines.map((line, i) => (
                  <div key={i} className="flex gap-3 hover:bg-zinc-900/70 px-1 rounded">
                    <span className="text-zinc-600 select-none w-9 text-right shrink-0">{i + 1}</span>
                    <span className="whitespace-pre-wrap break-all text-zinc-200">{line}</span>
                  </div>
                ))
              )}
            </div>
          </Card>
        </div>
      )}
    </div>
  );
}
