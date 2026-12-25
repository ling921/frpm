import { clsx, type ClassValue } from 'clsx';
import { twMerge } from 'tailwind-merge';
import type { ProviderType, TunnelModel, TunnelRuntimeState } from '@/api/types';

export function cn(...inputs: ClassValue[]) {
  return twMerge(clsx(inputs));
}

export function formatBytes(bytes: number | null | undefined): string {
  if (bytes == null || Number.isNaN(bytes) || bytes < 0) return '—';
  if (bytes === 0) return '0 B';
  const units = ['B', 'KB', 'MB', 'GB', 'TB'];
  const i = Math.min(Math.floor(Math.log(bytes) / Math.log(1024)), units.length - 1);
  const val = bytes / Math.pow(1024, i);
  return `${val >= 100 ? val.toFixed(0) : val >= 10 ? val.toFixed(1) : val.toFixed(2)} ${units[i]}`;
}

export function formatBandwidth(bytesPerSecond: number | null | undefined): string {
  if (bytesPerSecond == null || bytesPerSecond <= 0) return '—';
  const mbps = (bytesPerSecond * 8) / (1000 * 1000);
  if (mbps >= 1) return `${mbps >= 100 ? mbps.toFixed(0) : mbps.toFixed(1)} Mbps`;
  const kbps = (bytesPerSecond * 8) / 1000;
  return `${kbps.toFixed(0)} Kbps`;
}

export function formatRelativeTime(iso: string | null | undefined): string {
  if (!iso) return '从未';
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return '—';
  const diffSec = Math.round((Date.now() - date.getTime()) / 1000);
  if (diffSec < 10) return '刚刚';
  if (diffSec < 60) return `${diffSec} 秒前`;
  const diffMin = Math.round(diffSec / 60);
  if (diffMin < 60) return `${diffMin} 分钟前`;
  const diffHour = Math.round(diffMin / 60);
  if (diffHour < 24) return `${diffHour} 小时前`;
  const diffDay = Math.round(diffHour / 24);
  if (diffDay < 30) return `${diffDay} 天前`;
  return date.toLocaleDateString('zh-CN');
}

export function formatDateTime(iso: string | null | undefined): string {
  if (!iso) return '—';
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return '—';
  return date.toLocaleString('zh-CN', {
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    second: '2-digit',
    hour12: false,
  });
}

export function formatUptime(seconds: number): string {
  if (!seconds || seconds < 0) return '0 分钟';
  const d = Math.floor(seconds / 86400);
  const h = Math.floor((seconds % 86400) / 3600);
  const m = Math.floor((seconds % 3600) / 60);
  if (d > 0) return `${d} 天 ${h} 小时`;
  if (h > 0) return `${h} 小时 ${m} 分钟`;
  return `${Math.max(1, m)} 分钟`;
}

export function providerLabel(type: ProviderType): string {
  switch (type) {
    case 1:
    case 'SakuraFrp':
      return 'SakuraFrp';
    case 2:
    case 'LoliaFrp':
      return 'LoliaFrp';
    case 3:
    case 'MeFrp':
      return 'ME Frp';
    default:
      return String(type);
  }
}

export function runtimeStateInfo(state: TunnelRuntimeState): {
  label: string;
  tone: 'running' | 'warning' | 'danger' | 'neutral';
} {
  switch (state) {
    case 3:
    case 'Running':
      return { label: '运行中', tone: 'running' };
    case 2:
    case 'Starting':
      return { label: '启动中', tone: 'warning' };
    case 4:
    case 'Stopping':
      return { label: '停止中', tone: 'warning' };
    case 5:
    case 'Failed':
      return { label: '启动失败', tone: 'danger' };
    default:
      return { label: '已停止', tone: 'neutral' };
  }
}

export function isTunnelRunning(state: TunnelRuntimeState): boolean {
  return state === 3 || state === 'Running' || state === 2 || state === 'Starting';
}

export function isTunnelFailed(state: TunnelRuntimeState): boolean {
  return state === 5 || state === 'Failed';
}

export function tunnelPublicAddresses(tunnel: TunnelModel): string[] {
  const raw = tunnel.remoteAddress?.trim() || tunnel.providerDomain?.trim() || '';
  if (raw) {
    // If purely a port number and nodeAddress is known, combine as host:port
    if (/^\d+$/.test(raw) && tunnel.nodeAddress?.trim()) {
      return [`${tunnel.nodeAddress.trim()}:${raw}`];
    }
    const parts = raw
      .split(/[,;\n]+/)
      .map((s) => s.trim())
      .filter(Boolean);
    if (parts.length > 0) return parts;
  }
  if (tunnel.nodeAddress?.trim()) return [tunnel.nodeAddress.trim()];
  return [];
}

export function tunnelPublicAddress(tunnel: TunnelModel): string {
  const list = tunnelPublicAddresses(tunnel);
  return list.length > 0 ? list.join(', ') : '—';
}

export function tunnelLocalEndpoint(tunnel: TunnelModel): string {
  if (!tunnel.localAddress && !tunnel.localPort) return '—';
  if (tunnel.localAddress && tunnel.localPort) return `${tunnel.localAddress}:${tunnel.localPort}`;
  return tunnel.localAddress ?? String(tunnel.localPort);
}
