export type ProviderType = 1 | 2 | 3 | 'SakuraFrp' | 'LoliaFrp' | 'MeFrp';
export type TunnelRemoteState = 0 | 1 | 2 | 3 | 4 | 'Unknown' | 'Active' | 'Inactive' | 'RemoteMissing' | 'Deleted';
export type TunnelDesiredState = 0 | 1 | 'Stopped' | 'Running';
export type TunnelRuntimeState = 0 | 1 | 2 | 3 | 4 | 5 | 'Unknown' | 'Stopped' | 'Starting' | 'Running' | 'Stopping' | 'Failed';

export interface AuthUser {
  id: string;
  userName: string;
  mustChangePassword: boolean;
}

export interface ProviderCapabilitiesModel {
  canCreate: boolean;
  canEdit: boolean;
  canDelete: boolean;
  hasNodes: boolean;
  supportsDomains: boolean;
  supportsRemotePort: boolean;
  supportedProtocols?: string[] | null;
  protocols?: string[];
  supportsDualProtocol: boolean;
  requiresLocalEndpoint: boolean;
  maximumDomains: number;
  requiresCustomHttpDomain: boolean;
  supportsKick: boolean;
  supportsRemoteDisable: boolean;
  supportsTokenReset: boolean;
  supportsTrafficStats: boolean;
  supportsNodeStatus: boolean;
  supportsAnnouncements: boolean;
}

export interface ProviderAccountModel {
  id: string;
  providerType: ProviderType;
  displayName: string;
  apiBaseUrl: string;
  enabled: boolean;
  lastSyncAt: string | null;
  lastSyncSucceeded: boolean | null;
  lastSyncMessage: string | null;
  tunnelCount: number;
  capabilities: ProviderCapabilitiesModel;
  clientId?: string | null;
  hasClientSecret?: boolean;
  trafficLimitBytes?: number | null;
  trafficUsedBytes?: number | null;
  bandwidthLimitBytes?: number | null;
  userRole?: string | null;
}

export interface SaveProviderAccountRequest {
  id?: string | null;
  providerType: ProviderType;
  displayName: string;
  apiBaseUrl: string;
  enabled: boolean;
  accessToken?: string | null;
  refreshToken?: string | null;
  clientId?: string | null;
  clientSecret?: string | null;
}

export interface ProviderNodeModel {
  id: string;
  name: string;
  address?: string | null;
  available: boolean;
  region?: string | null;
  bandwidth?: string | null;
  allowedTypes?: string | null;
  portRange?: string | null;
  description?: string | null;
  loadPercent?: number | null;
  isOnline: boolean;
  needKyc: boolean;
  needBeian: boolean;
  isVip: boolean;
  trafficRatio?: number | null;
  regionGroup?: string | null;
}

export interface TunnelModel {
  id: string;
  providerAccountId: string;
  providerAccountName: string;
  providerType: ProviderType;
  remoteId: string;
  name: string;
  remark?: string | null;
  type: string;
  nodeId?: string | null;
  nodeName?: string | null;
  localAddress?: string | null;
  localPort?: number | null;
  remoteAddress?: string | null;
  providerStatus?: string | null;
  remoteState: TunnelRemoteState;
  desiredState: TunnelDesiredState;
  runtimeState: TunnelRuntimeState;
  runtimeMessage?: string | null;
  updatedAt: string;
  providerDomain?: string | null;
  nodeAddress?: string | null;
  todayTrafficInBytes?: number | null;
  todayTrafficOutBytes?: number | null;
  totalTrafficBytes?: number | null;
  isHidden?: boolean;
  isPinned?: boolean;
}

export interface SaveTunnelRequest {
  providerAccountId: string;
  tunnelId?: string | null;
  remoteId?: string | null;
  name: string;
  remark?: string | null;
  type: string;
  nodeId?: string | null;
  localAddress: string;
  localPort?: number | null;
  remotePort?: number | null;
  customDomain?: string | null;
  advancedOptions?: Record<string, string | null>;
}

export interface DashboardModel {
  accountCount: number;
  tunnelCount: number;
  runningCount: number;
  failedCount: number;
  remoteMissingCount: number;
}

export interface CliReadinessModel {
  providerType: ProviderType;
  providerLabel: string;
  hasActiveCli: boolean;
  activeVersion?: string | null;
  installedCount: number;
  tunnelCount: number;
}

export interface SystemSettingsModel {
  providerSyncIntervalSeconds: number;
  instanceId: string;
  operatingSystem: string;
  operatingSystemDescription: string;
  architecture: string;
  frameworkDescription: string;
  applicationVersion: string;
  firstStartedAt: string;
  lastStartedAt: string;
  uptimeSeconds: number;
  lastProviderSyncAt?: string | null;
  nextProviderSyncAt?: string | null;
}

export interface DashboardOverviewModel {
  summary: DashboardModel;
  todayTrafficInBytes: number;
  todayTrafficOutBytes: number;
  totalTrafficBytes: number;
  attentionTunnels: TunnelModel[];
  activeTunnels: TunnelModel[];
  accounts: ProviderAccountModel[];
  recentRuns: TunnelRunModel[];
  cliReadiness: CliReadinessModel[];
  systemSettings: SystemSettingsModel;
}

export interface TunnelRunModel {
  id: string;
  tunnelId: string;
  tunnelName: string;
  processId?: number | null;
  cliVersion: string;
  startedAt: string;
  endedAt?: string | null;
  exitCode?: number | null;
  summary?: string | null;
}

export interface LogTailModel {
  runId: string;
  nextCursor: number;
  lines: string[];
  endOfFile: boolean;
}

export interface CliPackageModel {
  id: string;
  providerType: ProviderType;
  version: string;
  operatingSystem: string;
  architecture: string;
  sha256: string;
  sourceUrl?: string | null;
  isActive: boolean;
  installedAt: string;
}

export interface InstallCliFromUrlRequest {
  providerType: ProviderType;
  version: string;
  url: string;
  sha256?: string | null;
  replaceExisting: boolean;
  activateAfterInstall: boolean;
}

export interface LocalEndpointTestRequest {
  address: string;
  port?: number | null;
  tunnelType: string;
}

export interface LocalEndpointTestResult {
  reachable: boolean;
  conclusive: boolean;
  testedAddress: string;
  port?: number | null;
  elapsedMilliseconds?: number | null;
  message: string;
}

export interface BatchOperationResult {
  successCount: number;
  errors: string[];
  hasErrors?: boolean;
}

export interface LogCleanupResult {
  deletedCount: number;
  skippedCount: number;
}

export interface UserPreferencesModel {
  themeMode: 'auto' | 'light' | 'dark' | string;
  themeLightPrimaryColor: string;
  themeLightSecondaryColor: string;
  themeDarkPrimaryColor: string;
  themeDarkSecondaryColor: string;
}

export interface BuiltInProviderDefinition {
  type: ProviderType;
  displayName: string;
  defaultApiBaseUrl: string;
  supportsOAuth: boolean;
  capabilities: ProviderCapabilitiesModel;
}

export interface CliDownloadGuideItem {
  providerType: ProviderType;
  officialDownloadUrl: string;
  steps: string[];
  recommendation: {
    isSupported: boolean;
    operatingSystem: string;
    architecture: string;
    recommendedDisplayText?: string | null;
    expectedFileName?: string | null;
    message?: string | null;
  };
}

export interface OAuthStartModel {
  authorizationUrl: string;
  state: string;
}
