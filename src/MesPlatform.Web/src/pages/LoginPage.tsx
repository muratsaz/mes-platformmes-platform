import { useState, type FormEvent } from 'react';
import { Navigate, useLocation, useNavigate } from 'react-router-dom';
import {
  AlertCircle,
  Cpu,
  Lock,
  LogIn,
  ShieldCheck,
  User,
} from 'lucide-react';
import { useAuth } from '../auth/AuthContext';
import { getApiErrorMessage } from '../api/client';

interface DemoAccount {
  label: string;
  role: string;
  username: string;
  password: string;
  badgeClass: string;
}

const DEMO_ACCOUNTS: DemoAccount[] = [
  {
    label: 'Admin',
    role: 'Tam Yetki',
    username: 'admin',
    password: 'Admin123!',
    badgeClass: 'border-emerald-200 bg-[#ECFDF5] text-[#065F46]',
  },
  {
    label: 'Üretim Müdürü',
    role: 'OEE & Planlama',
    username: 'manager',
    password: 'Manager123!',
    badgeClass: 'border-amber-200 bg-amber-50 text-amber-800',
  },
  {
    label: 'Operatör',
    role: 'Dokuma Hattı A',
    username: 'operator',
    password: 'Operator123!',
    badgeClass: 'border-sky-200 bg-sky-50 text-sky-800',
  },
];

export function LoginPage() {
  const { isAuthenticated, login } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();

  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  const fromPath =
    (location.state as { from?: { pathname?: string } } | null)?.from?.pathname || '/';

  if (isAuthenticated) {
    return <Navigate to={fromPath} replace />;
  }

  const executeLogin = async (userVal: string, passVal: string) => {
    setError(null);
    setSubmitting(true);
    try {
      await login(userVal.trim(), passVal);
      navigate(fromPath, { replace: true });
    } catch (err) {
      setError(
        getApiErrorMessage(err, 'Giriş başarısız. Kullanıcı adı veya şifreyi kontrol edin.'),
      );
    } finally {
      setSubmitting(false);
    }
  };

  const handleSubmit = (e: FormEvent) => {
    e.preventDefault();
    if (!username.trim() || !password) {
      setError('Kullanıcı adı ve şifre zorunludur.');
      return;
    }
    void executeLogin(username, password);
  };

  const handleDemoLogin = (account: DemoAccount) => {
    setUsername(account.username);
    setPassword(account.password);
    void executeLogin(account.username, account.password);
  };

  return (
    <div className="relative flex min-h-screen items-center justify-center overflow-hidden bg-[#F4F7F5] px-4 py-10">
      {/* Subtle Swiss engineering geometric grid pattern */}
      <div
        aria-hidden="true"
        className="pointer-events-none absolute inset-0 opacity-60"
        style={{
          backgroundImage:
            'linear-gradient(to right, #E2E8E5 1px, transparent 1px), linear-gradient(to bottom, #E2E8E5 1px, transparent 1px)',
          backgroundSize: '36px 36px',
        }}
      />
      {/* Subtle top-center radial soft emerald wash */}
      <div
        aria-hidden="true"
        className="pointer-events-none absolute inset-0"
        style={{
          background:
            'radial-gradient(circle at 50% 0%, rgba(4, 120, 87, 0.08), transparent 55%)',
        }}
      />

      <div className="relative w-full max-w-md">
        <div className="overflow-hidden rounded-2xl border border-[#E2E8E5] bg-white shadow-[0_14px_36px_-10px_rgba(15,23,42,0.10)]">
          {/* Forest-green top accent bar */}
          <div className="h-1.5 w-full bg-[#047857]" />

          <div className="p-7 sm:p-8">
            {/* Brand Header */}
            <div className="mb-6 flex items-center gap-3.5">
              <div className="flex h-12 w-12 shrink-0 items-center justify-center rounded-xl bg-[#047857] text-white shadow-sm">
                <Cpu className="h-6 w-6" />
              </div>
              <div>
                <div className="flex items-center gap-2">
                  <h1 className="text-lg font-extrabold tracking-tight text-slate-900">
                    MESPLATFORM
                  </h1>
                  <span className="rounded border border-[#A7F3D0] bg-[#ECFDF5] px-1.5 py-0.5 font-mono text-[10px] font-semibold text-[#065F46]">
                    MES v1
                  </span>
                </div>
                <p className="mt-0.5 text-xs text-slate-500">
                  Gerçek Zamanlı Üretim &amp; Makine İzleme Sistemi
                </p>
              </div>
            </div>

            {/* Error Banner */}
            {error && (
              <div className="mb-5 flex items-start gap-2.5 rounded-lg border border-red-200 bg-red-50 p-3 text-xs font-medium text-red-700">
                <AlertCircle className="mt-0.5 h-4 w-4 shrink-0 text-red-600" />
                <span>{error}</span>
              </div>
            )}

            {/* Form */}
            <form onSubmit={handleSubmit} className="space-y-4">
              <div>
                <label
                  htmlFor="username"
                  className="mb-1.5 block text-xs font-semibold uppercase tracking-wider text-slate-600"
                >
                  Kullanıcı Adı
                </label>
                <div className="relative">
                  <User className="pointer-events-none absolute top-1/2 left-3 h-4 w-4 -translate-y-1/2 text-slate-400" />
                  <input
                    id="username"
                    type="text"
                    autoComplete="username"
                    value={username}
                    onChange={(e) => setUsername(e.target.value)}
                    placeholder="admin, manager veya operator"
                    disabled={submitting}
                    className="w-full rounded-lg border border-slate-300 bg-white py-2.5 pr-3 pl-9 text-sm text-slate-900 placeholder-slate-400 transition focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20 focus:outline-none disabled:bg-slate-50 disabled:opacity-60"
                  />
                </div>
              </div>

              <div>
                <label
                  htmlFor="password"
                  className="mb-1.5 block text-xs font-semibold uppercase tracking-wider text-slate-600"
                >
                  Şifre
                </label>
                <div className="relative">
                  <Lock className="pointer-events-none absolute top-1/2 left-3 h-4 w-4 -translate-y-1/2 text-slate-400" />
                  <input
                    id="password"
                    type="password"
                    autoComplete="current-password"
                    value={password}
                    onChange={(e) => setPassword(e.target.value)}
                    placeholder="••••••••"
                    disabled={submitting}
                    className="w-full rounded-lg border border-slate-300 bg-white py-2.5 pr-3 pl-9 text-sm text-slate-900 placeholder-slate-400 transition focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20 focus:outline-none disabled:bg-slate-50 disabled:opacity-60"
                  />
                </div>
              </div>

              <button
                type="submit"
                disabled={submitting}
                className="flex w-full items-center justify-center gap-2 rounded-lg bg-[#047857] px-4 py-2.5 text-sm font-semibold text-white shadow-xs transition hover:bg-[#065F46] disabled:cursor-not-allowed disabled:opacity-60"
              >
                {submitting ? (
                  <>
                    <span className="h-4 w-4 animate-spin rounded-full border-2 border-white/30 border-t-white" />
                    <span>Giriş yapılıyor...</span>
                  </>
                ) : (
                  <>
                    <LogIn className="h-4 w-4" />
                    <span>Sisteme Giriş Yap</span>
                  </>
                )}
              </button>
            </form>

            {/* One-click Demo Accounts */}
            <div className="mt-6 border-t border-[#E2E8E5] pt-5">
              <div className="mb-3 flex items-center gap-1.5 text-[11px] font-semibold uppercase tracking-wider text-slate-500">
                <ShieldCheck className="h-3.5 w-3.5 text-[#047857]" />
                <span>Tek Tıkla Demo Girişi</span>
              </div>
              <div className="grid grid-cols-3 gap-2">
                {DEMO_ACCOUNTS.map((acc) => (
                  <button
                    key={acc.username}
                    type="button"
                    disabled={submitting}
                    onClick={() => handleDemoLogin(acc)}
                    className="group flex flex-col items-start rounded-lg border border-[#E2E8E5] bg-[#F8FAF9] p-2.5 text-left transition hover:border-[#047857]/40 hover:bg-[#ECFDF5]/60 hover:shadow-xs disabled:opacity-50"
                  >
                    <span className="text-xs font-bold text-slate-900 group-hover:text-[#065F46]">
                      {acc.label}
                    </span>
                    <span className="mt-0.5 text-[10px] font-medium text-slate-500">
                      {acc.role}
                    </span>
                    <span
                      className={`mt-2 rounded border px-1.5 py-0.5 font-mono text-[10px] font-semibold ${acc.badgeClass}`}
                    >
                      {acc.username}
                    </span>
                  </button>
                ))}
              </div>
            </div>
          </div>
        </div>

        <p className="mt-4 text-center font-mono text-[11px] text-slate-500">
          Industrial SCADA / MES Telemetry Platform · JWT + SignalR
        </p>
      </div>
    </div>
  );
}
