import React, { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { KeyRound, LogOut, ShieldAlert } from 'lucide-react';
import { toast } from 'sonner';
import { api } from '@/api/client';
import { useAuth } from '@/context/AuthContext';
import { Button, Card, Field, Input } from '@/components/ui/primitives';

export function ChangePasswordPage() {
  const [currentPassword, setCurrentPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const { user, setUser, logout } = useAuth();
  const navigate = useNavigate();

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    if (newPassword.length < 8) {
      setError('新密码长度至少为 8 位。');
      return;
    }
    if (newPassword !== confirmPassword) {
      setError('两次输入的新密码不一致。');
      return;
    }

    setSubmitting(true);
    try {
      const updated = await api.auth.changePassword(currentPassword, newPassword);
      setUser(updated);
      toast.success('管理员密码已更新');
      navigate('/', { replace: true });
    } catch (err: any) {
      setError(err?.message || '修改密码失败');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="min-h-screen flex items-center justify-center bg-canvas px-4 py-12">
      <div className="w-full max-w-md space-y-5">
        <div className="text-center space-y-2">
          <div className="mx-auto w-11 h-11 rounded-2xl bg-warning/15 border border-warning/30 flex items-center justify-center text-warning">
            <ShieldAlert className="w-5 h-5" />
          </div>
          <h1 className="text-xl font-semibold tracking-tight text-ink">修改管理员密码</h1>
          <p className="text-xs text-ink-muted">
            {user?.mustChangePassword
              ? '当前账号使用了初始密码或重置临时密码，修改完成后才能进入控制台。'
              : '更新密码后，其他已有登录会话将自动失效。'}
          </p>
        </div>

        <Card className="p-6">
          <form onSubmit={handleSubmit} className="space-y-4">
            {error && (
              <div className="px-3 py-2.5 rounded-lg bg-danger/10 border border-danger/25 text-xs text-danger">
                {error}
              </div>
            )}

            <Field label="当前密码" required>
              <Input
                type="password"
                autoFocus
                autoComplete="current-password"
                value={currentPassword}
                onChange={(e) => setCurrentPassword(e.target.value)}
                placeholder="输入当前密码"
              />
            </Field>

            <Field label="新密码" hint="至少 8 位字符，建议包含字母与数字" required>
              <Input
                type="password"
                autoComplete="new-password"
                value={newPassword}
                onChange={(e) => setNewPassword(e.target.value)}
                placeholder="输入新密码"
              />
            </Field>

            <Field label="确认新密码" required>
              <Input
                type="password"
                autoComplete="new-password"
                value={confirmPassword}
                onChange={(e) => setConfirmPassword(e.target.value)}
                placeholder="再次输入新密码"
              />
            </Field>

            <div className="flex items-center gap-2 pt-1">
              <Button type="submit" variant="primary" className="flex-1" disabled={submitting}>
                <KeyRound className="w-4 h-4" />
                <span>{submitting ? '正在保存...' : '确认修改'}</span>
              </Button>
              <Button
                variant="outline"
                onClick={async () => {
                  await logout();
                  navigate('/login', { replace: true });
                }}
              >
                <LogOut className="w-4 h-4" />
                <span>退出</span>
              </Button>
            </div>
          </form>
        </Card>
      </div>
    </div>
  );
}
