import type {
  AuthUser,
  BatchOperationResult,
  BuiltInProviderDefinition,
  CliDownloadGuideItem,
  CliPackageModel,
  DashboardOverviewModel,
  InstallCliFromUrlRequest,
  LocalEndpointTestRequest,
  LocalEndpointTestResult,
  LogCleanupResult,
  LogTailModel,
  OAuthStartModel,
  ProviderAccountModel,
  ProviderNodeModel,
  ProviderType,
  SaveProviderAccountRequest,
  SaveTunnelRequest,
  SystemSettingsModel,
  TunnelModel,
  TunnelRunModel,
  UserPreferencesModel,
} from './types';

export class ApiError extends Error {
  status: number;
  code?: string;

  constructor(status: number, message: string, code?: string) {
    super(message);
    this.status = status;
    this.code = code;
  }
}

async function request<T>(url: string, init?: RequestInit): Promise<T> {
  const headers = new Headers(init?.headers);
  if (init?.body && !(init.body instanceof FormData) && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json');
  }

  const res = await fetch(url, {
    ...init,
    headers,
    credentials: 'include',
  });

  if (!res.ok) {
    let message = `请求失败 (${res.status})`;
    let code: string | undefined;
    try {
      const text = await res.text();
      if (text) {
        const trimmed = text.trimStart();
        if (trimmed.startsWith('<!DOCTYPE') || trimmed.startsWith('<!doctype') || trimmed.startsWith('<html')) {
          message = `网关或隧道返回异常页面 (HTTP ${res.status})；若刚切换了当前访问所依赖的 CLI 版本，请稍等几秒后刷新页面。`;
        } else {
          try {
            const parsed = JSON.parse(text);
            message = parsed.detail || parsed.message || parsed.title || text;
            code = parsed.code;
          } catch {
            message = text.length > 240 ? `${text.slice(0, 240)}…` : text;
          }
        }
      }
    } catch {
      // ignore body parse errors
    }
    throw new ApiError(res.status, message, code);
  }

  if (res.status === 204) {
    return undefined as T;
  }
  const contentType = res.headers.get('content-type') || '';
  if (!contentType.includes('application/json')) {
    return undefined as T;
  }
  return (await res.json()) as T;
}

export const api = {
  auth: {
    me: () => request<AuthUser>('/api/auth/me'),
    login: (userName: string, password: string, rememberMe = true) =>
      request<AuthUser>('/api/auth/login', {
        method: 'POST',
        body: JSON.stringify({ userName, password, rememberMe }),
      }),
    logout: () => request<void>('/api/auth/logout', { method: 'POST' }),
    changePassword: (currentPassword: string, newPassword: string) =>
      request<AuthUser>('/api/auth/change-password', {
        method: 'POST',
        body: JSON.stringify({ currentPassword, newPassword }),
      }),
  },

  dashboard: {
    overview: () => request<DashboardOverviewModel>('/api/tunnels/overview'),
  },

  tunnels: {
    list: () => request<TunnelModel[]>('/api/tunnels'),
    localAddresses: () => request<string[]>('/api/tunnels/local-addresses'),
    save: (data: SaveTunnelRequest) =>
      request<TunnelModel>('/api/tunnels', {
        method: 'POST',
        body: JSON.stringify(data),
      }),
    delete: (id: string) => request<void>(`/api/tunnels/${id}`, { method: 'DELETE' }),
    start: (id: string) => request<void>(`/api/tunnels/${id}/start`, { method: 'POST' }),
    stop: (id: string) => request<void>(`/api/tunnels/${id}/stop`, { method: 'POST' }),
    kick: (id: string) => request<void>(`/api/tunnels/${id}/kick`, { method: 'POST' }),
    setHidden: (id: string, isHidden: boolean) =>
      request<void>(`/api/tunnels/${id}/hidden`, {
        method: 'POST',
        body: JSON.stringify({ isHidden }),
      }),
    setPinned: (id: string, isPinned: boolean) =>
      request<void>(`/api/tunnels/${id}/pinned`, {
        method: 'POST',
        body: JSON.stringify({ isPinned }),
      }),
    testLocalEndpoint: (data: LocalEndpointTestRequest) =>
      request<LocalEndpointTestResult>('/api/tunnels/test-local-endpoint', {
        method: 'POST',
        body: JSON.stringify(data),
      }),
    runs: (tunnelId?: string) =>
      request<TunnelRunModel[]>(tunnelId ? `/api/tunnels/runs?tunnelId=${encodeURIComponent(tunnelId)}` : '/api/tunnels/runs'),
    batchStart: (tunnelIds: string[]) =>
      request<BatchOperationResult>('/api/tunnels/batch/start', {
        method: 'POST',
        body: JSON.stringify({ tunnelIds }),
      }),
    batchStop: (tunnelIds: string[]) =>
      request<BatchOperationResult>('/api/tunnels/batch/stop', {
        method: 'POST',
        body: JSON.stringify({ tunnelIds }),
      }),
    batchKick: (tunnelIds: string[]) =>
      request<BatchOperationResult>('/api/tunnels/batch/kick', {
        method: 'POST',
        body: JSON.stringify({ tunnelIds }),
      }),
    batchDelete: (tunnelIds: string[]) =>
      request<BatchOperationResult>('/api/tunnels/batch/delete', {
        method: 'POST',
        body: JSON.stringify({ tunnelIds }),
      }),
    batchHidden: (tunnelIds: string[], isHidden: boolean) =>
      request<BatchOperationResult>('/api/tunnels/batch/hidden', {
        method: 'POST',
        body: JSON.stringify({ tunnelIds, isHidden }),
      }),
    setAllRunning: (running: boolean) =>
      request<void>('/api/tunnels/batch/all', {
        method: 'POST',
        body: JSON.stringify({ running }),
      }),
  },

  providers: {
    list: () => request<ProviderAccountModel[]>('/api/provider-accounts'),
    save: (data: SaveProviderAccountRequest) =>
      request<ProviderAccountModel>('/api/provider-accounts', {
        method: 'POST',
        body: JSON.stringify(data),
      }),
    delete: (id: string) => request<void>(`/api/provider-accounts/${id}`, { method: 'DELETE' }),
    sync: (id: string) => request<void>(`/api/provider-accounts/${id}/sync`, { method: 'POST' }),
    nodes: (id: string) => request<ProviderNodeModel[]>(`/api/provider-accounts/${id}/nodes`),
    startLoliaOAuth: (data: {
      accountId?: string | null;
      displayName: string;
      apiBaseUrl: string;
      clientId: string;
      clientSecret?: string | null;
      callbackUrl: string;
      enabled?: boolean;
    }) =>
      request<OAuthStartModel>('/api/oauth/lolia/start', {
        method: 'POST',
        body: JSON.stringify(data),
      }),
  },

  cli: {
    list: () => request<CliPackageModel[]>('/api/cli-packages'),
    installFromUrl: (data: InstallCliFromUrlRequest) =>
      request<CliPackageModel>('/api/cli-packages/url', {
        method: 'POST',
        body: JSON.stringify(data),
      }),
    upload: (params: {
      providerType: ProviderType;
      version: string;
      file: File;
      sha256?: string;
      replaceExisting: boolean;
      activateAfterInstall: boolean;
    }) => {
      const form = new FormData();
      form.append('providerType', String(params.providerType));
      form.append('version', params.version);
      form.append('file', params.file);
      if (params.sha256) form.append('sha256', params.sha256);
      form.append('replaceExisting', String(params.replaceExisting));
      form.append('activateAfterInstall', String(params.activateAfterInstall));
      return request<CliPackageModel>('/api/cli-packages/upload', {
        method: 'POST',
        body: form,
      });
    },
    activate: (id: string, restartRunningTunnels = true) =>
      request<void>(`/api/cli-packages/${id}/activate?restartRunningTunnels=${restartRunningTunnels}`, {
        method: 'POST',
      }),
    delete: (id: string) => request<void>(`/api/cli-packages/${id}`, { method: 'DELETE' }),
  },

  logs: {
    tail: (runId: string, cursor = 0, maxLines = 300) =>
      request<LogTailModel>(`/api/logs/${runId}/tail?cursor=${cursor}&maxLines=${maxLines}`),
    exportUrl: (runId: string) => `/api/logs/${runId}/export`,
    cleanup: (excludedRunIds: string[] = [], tunnelId?: string) =>
      request<LogCleanupResult>('/api/logs/cleanup', {
        method: 'POST',
        body: JSON.stringify({ excludedRunIds, tunnelId: tunnelId || null }),
      }),
  },

  settings: {
    get: () => request<SystemSettingsModel>('/api/system-settings'),
    save: (providerSyncIntervalSeconds: number) =>
      request<SystemSettingsModel>('/api/system-settings', {
        method: 'PUT',
        body: JSON.stringify({ providerSyncIntervalSeconds }),
      }),
    syncNow: () => request<void>('/api/system-settings/sync-now', { method: 'POST' }),
  },

  preferences: {
    get: () => request<UserPreferencesModel>('/api/user-preferences'),
    save: (data: UserPreferencesModel) =>
      request<UserPreferencesModel>('/api/user-preferences', {
        method: 'PUT',
        body: JSON.stringify(data),
      }),
  },

  catalog: {
    providers: () => request<BuiltInProviderDefinition[]>('/api/catalog/providers'),
    cliDownloads: (os: string, arch: string) =>
      request<CliDownloadGuideItem[]>(`/api/catalog/cli-downloads?os=${encodeURIComponent(os)}&arch=${encodeURIComponent(arch)}`),
  },
};
