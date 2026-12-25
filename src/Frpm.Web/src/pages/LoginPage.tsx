import React, { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { ArrowRight, Lock, ShieldCheck } from 'lucide-react';
import { toast } from 'sonner';
import { useAuth } from '@/context/AuthContext';
import { Button, Card, Field, Input } from '@/components/ui/primitives';

export function LoginPage() {
  const [userName, setUserName] = useState('admin');
  const [password, setPassword] = useState('');
  const [rememberMe, setRememberMe] = useState(true);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const { login } = useAuth();
  const navigate = useNavigate();

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      const user = await login(userName.trim(), password, rememberMe);
      if (user.mustChangePassword) {
        toast.info('首次登录或密码重置后，请先修改管理员密码。');
        navigate('/change-password', { replace: true });
      } else {
        navigate('/', { replace: true });
      }
    } catch (err: any) {
      setError(err?.message || '登录失败，请检查用户名或密码。');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="min-h-screen flex items-center justify-center bg-canvas px-4 py-12">
      <div className="w-full max-w-sm space-y-6">
        <div className="text-center space-y-2">
          <div className="mx-auto w-11 h-11 rounded-2xl bg-accent flex items-center justify-center text-white font-bold text-lg shadow-sm">
            F
          </div>
          <h1 className="text-xl font-semibold tracking-tight text-ink">登录 FRPM 控制台</h1>
          <p className="text-xs text-ink-muted">集中管理第三方 FRP 供应商、隧道与本地 CLI</p>
        </div>

        <Card className="p-6">
          <form onSubmit={handleSubmit} className="space-y-4">
            {error && (
              <div className="px-3 py-2.5 rounded-lg bg-danger/10 border border-danger/25 text-xs text-danger">
                {error}
              </div>
            )}

            <Field label="管理员用户名" required>
              <Input
                autoFocus
                autoComplete="username"
                value={userName}
                onChange={(e) => setUserName(e.target.value)}
                placeholder="admin"
              />
            </Field>

            <Field label="密码" required>
              <Input
                type="password"
                autoComplete="current-password"
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                placeholder="请输入密码"
              />
            </Field>

            <label className="flex items-center gap-2 text-xs text-ink-secondary cursor-pointer select-none">
              <input
                type="checkbox"
                checked={rememberMe}
                onChange={(e) => setRememberMe(e.target.checked)}
                className="rounded border-line accent-accent"
              />
              <span>保持登录状态（14 天）</span>
            </label>

            <Button type="submit" variant="primary" className="w-full" disabled={submitting}>
              <Lock className="w-4 h-4" />
              <span>{submitting ? '正在验证...' : '登录'}</span>
              <ArrowRight className="w-4 h-4 ml-auto" />
            </Button>
          </form>
        </Card>

        <div className="flex items-center justify-center gap-1.5 text-[11px] text-ink-muted">
          <ShieldCheck className="w-3.5 h-3.5" />
          <span>忘记密码可通过容器参数 --reset-admin-password 重置</span>
        </div>
      </div>
    </div>
  );
}
