import React, { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  CheckCircle2,
  Download,
  ExternalLink,
  Link2,
  Package,
  Server,
  Trash2,
  Upload,
} from 'lucide-react';
import { toast } from 'sonner';
import { api } from '@/api/client';
import { useConfirm } from '@/context/ConfirmContext';
import type { ProviderType } from '@/api/types';
import { Badge, Button, Card, EmptyState, Field, Input, Modal, Select } from '@/components/ui/primitives';
import { formatDateTime, providerLabel } from '@/lib/format';

export function CliPackagesPage() {
  const queryClient = useQueryClient();
  const confirm = useConfirm();
  const [installMode, setInstallMode] = useState<'url' | 'upload' | null>(null);

  const [providerType, setProviderType] = useState<ProviderType>(1);
  const [version, setVersion] = useState('');
  const [downloadUrl, setDownloadUrl] = useState('');
  const [sha256, setSha256] = useState('');
  const [file, setFile] = useState<File | null>(null);
  const [replaceExisting, setReplaceExisting] = useState(false);
  const [activateAfterInstall, setActivateAfterInstall] = useState(true);

  const { data: packages = [], isLoading } = useQuery({
    queryKey: ['cli-packages'],
    queryFn: api.cli.list,
  });

  const { data: settings } = useQuery({
    queryKey: ['settings'],
    queryFn: api.settings.get,
  });

  const { data: guides = [] } = useQuery({
    queryKey: ['cli-guides', settings?.operatingSystem, settings?.architecture],
    queryFn: () => api.catalog.cliDownloads(settings?.operatingSystem || '', settings?.architecture || ''),
    enabled: Boolean(settings),
  });

  const invalidate = () => {
    queryClient.invalidateQueries({ queryKey: ['cli-packages'] });
    queryClient.invalidateQueries({ queryKey: ['overview'] });
  };

  const openModal = (mode: 'url' | 'upload') => {
    setInstallMode(mode);
    setVersion('');
    setDownloadUrl('');
    setSha256('');
    setFile(null);
    setReplaceExisting(false);
    setActivateAfterInstall(true);
  };

  const installUrlMutation = useMutation({
    mutationFn: () =>
      api.cli.installFromUrl({
        providerType,
        version: version.trim(),
        url: downloadUrl.trim(),
        sha256: sha256.trim() || null,
        replaceExisting,
        activateAfterInstall,
      }),
    onSuccess: () => {
      toast.success('CLI 软件包安装成功');
      setInstallMode(null);
      invalidate();
    },
    onError: (e: any) => toast.error(e?.message || '安装失败'),
  });

  const uploadMutation = useMutation({
    mutationFn: () => {
      if (!file) throw new Error('请选择安装包文件');
      return api.cli.upload({
        providerType,
        version: version.trim(),
        file,
        sha256: sha256.trim() || undefined,
        replaceExisting,
        activateAfterInstall,
      });
    },
    onSuccess: () => {
      toast.success('CLI 软件包上传并安装成功');
      setInstallMode(null);
      invalidate();
    },
    onError: (e: any) => toast.error(e?.message || '上传失败'),
  });

  const activateMutation = useMutation({
    mutationFn: (id: string) => api.cli.activate(id, true),
    onSuccess: () => {
      toast.success('已切换激活版本并重启受影响隧道');
      invalidate();
    },
    onError: (e: any) => toast.error(e?.message || '激活失败'),
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => api.cli.delete(id),
    onSuccess: () => {
      toast.success('已删除 CLI 版本');
      invalidate();
    },
    onError: (e: any) => toast.error(e?.message || '删除失败'),
  });

  return (
    <div className="flex-1 flex flex-col gap-6">
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
        <div>
          <h1 className="text-xl font-semibold tracking-tight text-ink">CLI 版本管理</h1>
          <p className="text-xs text-ink-muted mt-0.5">
            按当前服务器平台上传或直链安装各供应商专用的 frpc 客户端
          </p>
        </div>
        <div className="flex items-center gap-2">
          <Button variant="secondary" size="sm" onClick={() => openModal('url')}>
            <Link2 className="w-3.5 h-3.5" />
            <span>直链安装</span>
          </Button>
          <Button variant="primary" size="sm" onClick={() => openModal('upload')}>
            <Upload className="w-3.5 h-3.5" />
            <span>上传安装包</span>
          </Button>
        </div>
      </div>

      {/* Platform + Official Download Recommendations */}
      <Card className="p-4 space-y-3">
        <div className="flex items-center justify-between gap-2 flex-wrap">
          <div className="flex items-center gap-2 text-xs font-medium text-ink">
            <Server className="w-4 h-4 text-accent" />
            <span>
              当前运行平台：{settings?.operatingSystem || '检测中'} / {settings?.architecture || '...'}
            </span>
          </div>
          <span className="text-[11px] text-ink-muted">
            请下载与运行 FRPM 的宿主机/容器一致的 frpc（非浏览器所在设备）
          </span>
        </div>

        {guides.length > 0 && (
          <div className="grid grid-cols-1 md:grid-cols-3 gap-3">
            {guides.map((g) => (
              <div
                key={String(g.providerType)}
                className="p-3 rounded-xl bg-subtle/60 border border-line/70 flex flex-col justify-between gap-2"
              >
                <div className="space-y-1">
                  <div className="flex items-center justify-between">
                    <span className="text-xs font-semibold text-ink">{providerLabel(g.providerType)}</span>
                    <a
                      href={g.officialDownloadUrl}
                      target="_blank"
                      rel="noreferrer"
                      className="text-[11px] text-accent hover:underline inline-flex items-center gap-1"
                    >
                      <span>官方下载</span>
                      <ExternalLink className="w-3 h-3" />
                    </a>
                  </div>
                  <div className="text-[11px] text-ink-secondary">
                    {g.recommendation.isSupported
                      ? `推荐：${g.recommendation.recommendedDisplayText}`
                      : g.recommendation.message}
                  </div>
                  {g.recommendation.expectedFileName && (
                    <div className="font-mono text-[10px] text-ink-muted truncate">
                      {g.recommendation.expectedFileName}
                    </div>
                  )}
                </div>
              </div>
            ))}
          </div>
        )}
      </Card>

      {/* Installed Packages */}
      {isLoading ? (
        <Card className="p-6 space-y-3 animate-pulse">
          {[1, 2, 3].map((i) => (
            <div key={i} className="h-12 bg-subtle rounded-lg" />
          ))}
        </Card>
      ) : packages.length === 0 ? (
        <EmptyState
          icon={<Package className="w-5 h-5" />}
          title="尚未安装任何 frpc"
          description="请参考上方官方下载建议获取对应平台安装包，再点击右上角上传或直链安装。"
          action={
            <Button variant="primary" size="sm" onClick={() => openModal('upload')}>
              <Upload className="w-3.5 h-3.5" />
              <span>上传安装包</span>
            </Button>
          }
        />
      ) : (
        <Card className="flex-1 flex flex-col overflow-hidden">
          <div className="overflow-x-auto flex-1">
            <table className="w-full text-left border-collapse">
              <thead>
                <tr className="border-b border-line bg-subtle/50 text-[11px] font-medium text-ink-muted uppercase tracking-wider">
                  <th className="py-2.5 px-4">供应商</th>
                  <th className="py-2.5 px-4">版本</th>
                  <th className="py-2.5 px-4">平台</th>
                  <th className="py-2.5 px-4">SHA-256</th>
                  <th className="py-2.5 px-4">安装时间</th>
                  <th className="py-2.5 px-4 text-right">操作</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-line text-sm">
                {packages.map((pkg) => (
                  <tr key={pkg.id} className="hover:bg-subtle/40 transition-colors">
                    <td className="py-3 px-4 font-medium text-ink">
                      {providerLabel(pkg.providerType)}
                    </td>
                    <td className="py-3 px-4">
                      <div className="flex items-center gap-2">
                        <span className="font-mono text-xs text-ink">{pkg.version}</span>
                        {pkg.isActive && (
                          <Badge tone="running" className="text-[10px]">
                            <CheckCircle2 className="w-3 h-3" /> 当前激活
                          </Badge>
                        )}
                      </div>
                    </td>
                    <td className="py-3 px-4 text-xs font-mono text-ink-secondary">
                      {pkg.operatingSystem}/{pkg.architecture}
                    </td>
                    <td className="py-3 px-4 text-xs font-mono text-ink-muted">
                      {pkg.sha256 ? `${pkg.sha256.slice(0, 12)}…` : '—'}
                    </td>
                    <td className="py-3 px-4 text-xs text-ink-muted whitespace-nowrap">
                      {formatDateTime(pkg.installedAt)}
                    </td>
                    <td className="py-3 px-4 text-right whitespace-nowrap">
                      <div className="inline-flex items-center gap-1.5">
                        {!pkg.isActive && (
                          <>
                            <Button
                              variant="secondary"
                              size="sm"
                              disabled={activateMutation.isPending}
                              onClick={() => activateMutation.mutate(pkg.id)}
                            >
                              设为激活
                            </Button>
                            <Button
                              variant="ghost"
                              size="icon"
                              onClick={async () => {
                                const ok = await confirm({
                                  title: '删除 CLI 版本',
                                  description: `确定删除 ${providerLabel(pkg.providerType)} ${pkg.version} 吗？既有运行历史记录会保留。`,
                                  confirmText: '确认删除',
                                });
                                if (ok) deleteMutation.mutate(pkg.id);
                              }}
                              title="删除版本"
                            >
                              <Trash2 className="w-3.5 h-3.5 text-danger" />
                            </Button>
                          </>
                        )}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Card>
      )}

      {/* Install Modal */}
      <Modal
        open={installMode !== null}
        onClose={() => setInstallMode(null)}
        title={installMode === 'url' ? '从直链安装 frpc' : '上传本地 frpc 安装包'}
        description={
          installMode === 'url'
            ? '仅接受安装包的最终 HTTP/HTTPS 文件直链（不支持下载中心 HTML 页面）。'
            : '支持 .zip、.tar.gz 或直接上传可执行文件。'
        }
        footer={
          <>
            <Button variant="ghost" onClick={() => setInstallMode(null)}>
              取消
            </Button>
            <Button
              variant="primary"
              disabled={
                installUrlMutation.isPending ||
                uploadMutation.isPending ||
                !version.trim() ||
                (installMode === 'url' ? !downloadUrl.trim() : !file)
              }
              onClick={() =>
                installMode === 'url' ? installUrlMutation.mutate() : uploadMutation.mutate()
              }
            >
              <Download className="w-3.5 h-3.5" />
              <span>
                {installUrlMutation.isPending || uploadMutation.isPending ? '正在安装...' : '开始安装'}
              </span>
            </Button>
          </>
        }
      >
        <div className="space-y-4">
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <Field label="供应商" required>
              <Select
                value={String(providerType)}
                onChange={(e) => setProviderType(Number(e.target.value) as ProviderType)}
              >
                <option value="1">SakuraFrp</option>
                <option value="2">LoliaFrp</option>
                <option value="3">ME Frp</option>
              </Select>
            </Field>
            <Field label="版本号" required>
              <Input value={version} onChange={(e) => setVersion(e.target.value)} placeholder="例如：0.51.0" />
            </Field>
          </div>

          {installMode === 'url' ? (
            <Field label="文件直链 (HTTP/HTTPS)" required>
              <Input
                value={downloadUrl}
                onChange={(e) => setDownloadUrl(e.target.value)}
                placeholder="https://.../frpc_linux_amd64.tar.gz"
              />
            </Field>
          ) : (
            <Field label="选择安装包文件" required>
              <input
                type="file"
                onChange={(e) => setFile(e.target.files?.[0] ?? null)}
                className="block w-full text-xs text-ink-secondary file:mr-3 file:py-2 file:px-3 file:rounded-lg file:border file:border-line file:bg-subtle file:text-xs file:font-medium file:text-ink hover:file:bg-hover cursor-pointer"
              />
            </Field>
          )}

          <Field label="期望 SHA-256（可选）" hint="填写后将在安装前自动校验文件完整性">
            <Input
              value={sha256}
              onChange={(e) => setSha256(e.target.value)}
              placeholder="64 位十六进制 SHA-256"
              className="font-mono text-xs"
            />
          </Field>

          <div className="space-y-2 pt-1">
            <label className="flex items-center gap-2 text-xs text-ink-secondary cursor-pointer">
              <input
                type="checkbox"
                checked={activateAfterInstall}
                onChange={(e) => setActivateAfterInstall(e.target.checked)}
                className="rounded border-line accent-accent"
              />
              <span>安装完成后立即激活此版本</span>
            </label>
            <label className="flex items-center gap-2 text-xs text-ink-secondary cursor-pointer">
              <input
                type="checkbox"
                checked={replaceExisting}
                onChange={(e) => setReplaceExisting(e.target.checked)}
                className="rounded border-line accent-accent"
              />
              <span>若同版本已存在则覆盖替换</span>
            </label>
          </div>
        </div>
      </Modal>
    </div>
  );
}
