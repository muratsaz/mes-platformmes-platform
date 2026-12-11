import { useState } from 'react';
import { Link, NavLink, Outlet, useNavigate } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import {
  Activity,
  BarChart3,
  Bell,
  ClipboardList,
  Clock,
  Cpu,
  LogOut,
  Menu,
  Sliders,
  X,
} from 'lucide-react';
import { useAuth } from '../auth/AuthContext';
import { useSignalR } from '../realtime/SignalRContext';
import { dashboardApi } from '../api/endpoints';
import type { RoleName } from '../types/mes';

interface NavItem {
  to: string;
  label: string;
  icon: typeof Activity;
  allowedRoles?: RoleName[];
  showAlertBadge?: boolean;
}

const NAV_ITEMS: NavItem[] = [
  { to: '/', label: 'Canlı Dashboard', icon: Activity },
  { to: '/downtimes', label: 'Duruş Yönetimi', icon: Clock },
  { to: '/alerts', label: 'Alarm Merkezi', icon: Bell, showAlertBadge: true },
  { to: '/work-orders', label: 'İş Emirleri', icon: ClipboardList },
  { to: '/reports', label: 'OEE & Raporlar', icon: BarChart3 },
  {
    to: '/admin',
    label: 'Yönetim & Demo',
    icon: Sliders,
    allowedRoles: ['Admin', 'ProductionManager'],
  },
];

const ROLE_LABELS: Record<string, { label: string; className: string }> = {
  Admin: {
    label: 'Admin',
    className: 'border-emerald-200 bg-[#ECFDF5] text-[#065F46]',
  },
  ProductionManager: {
    label: 'Üretim Müdürü',
    className: 'border-amber-200 bg-amber-50 text-amber-800',
  },
  Operator: {
    label: 'Operatör',
    className: 'border-sky-200 bg-sky-50 text-sky-800',
  },
};

export function Layout() {
  const { user, logout, hasRole } = useAuth();
  const { connectionState, lastEventAt } = useSignalR();
  const navigate = useNavigate();
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false);

  const { data: summary } = useQuery({
    queryKey: ['dashboard', 'summary'],
    queryFn: dashboardApi.getSummary,
    refetchInterval: 15000,
  });

  const activeAlertsCount = summary?.activeAlertsCount ?? 0;
  const criticalAlertsCount = summary?.criticalAlertsCount ?? 0;

  const visibleNavItems = NAV_ITEMS.filter(
    (item) => !item.allowedRoles || hasRole(...item.allowedRoles),
  );

  const handleLogout = async () => {
    await logout();
    navigate('/login', { replace: true });
  };

  const roleBadge = ROLE_LABELS[user?.roleName ?? ''] ?? {
    label: user?.roleName ?? 'Kullanıcı',
    className: 'border-[#E2E8E5] bg-slate-100 text-slate-700',
  };

  const userInitials = (user?.fullName ?? user?.username ?? 'U')
    .split(' ')
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part[0]?.toUpperCase() ?? '')
    .join('');

  const signalrBadge =
    connectionState === 'Connected'
      ? {
          dot: 'bg-[#059669] animate-pulse',
          ring: 'border-emerald-200 bg-[#ECFDF5] text-[#065F46]',
          label: 'Canlı Akış',
        }
      : connectionState === 'Reconnecting'
        ? {
            dot: 'bg-[#D97706] animate-ping',
            ring: 'border-amber-200 bg-amber-50 text-amber-800',
            label: 'Bağlanıyor...',
          }
        : {
            dot: 'bg-[#DC2626]',
            ring: 'border-red-200 bg-red-50 text-red-700',
            label: 'Bağlantı Yok',
          };

  const renderSidebarLinks = (onNavigate?: () => void) => (
    <nav className="flex-1 space-y-1 px-3 py-4">
      {visibleNavItems.map((item) => {
        const Icon = item.icon;
        return (
          <NavLink
            key={item.to}
            to={item.to}
            end={item.to === '/'}
            onClick={onNavigate}
            className={({ isActive }) =>
              `group relative flex items-center justify-between rounded-lg border px-3 py-2.5 text-sm font-medium transition-all ${
                isActive
                  ? 'border-[#A7F3D0] bg-[#ECFDF5] font-semibold text-[#065F46] shadow-[0_1px_2px_rgba(4,120,87,0.06)]'
                  : 'border-transparent text-slate-600 hover:bg-[#F4F7F5] hover:text-slate-900'
              }`
            }
          >
            {({ isActive }) => (
              <>
                {isActive && (
                  <span
                    aria-hidden="true"
                    className="absolute top-1.5 bottom-1.5 left-0 w-1 rounded-r-full bg-[#047857]"
                  />
                )}
                <span className="flex items-center gap-3">
                  <Icon
                    className={`h-4 w-4 shrink-0 transition-colors ${
                      isActive
                        ? 'text-[#047857]'
                        : 'text-slate-400 group-hover:text-slate-700'
                    }`}
                  />
                  <span>{item.label}</span>
                </span>
                {item.showAlertBadge && activeAlertsCount > 0 && (
                  <span
                    className={`font-mono tabular-nums rounded-full px-2 py-0.5 text-[11px] font-bold ${
                      criticalAlertsCount > 0
                        ? 'bg-[#DC2626] text-white'
                        : 'border border-amber-200 bg-amber-50 text-amber-700'
                    }`}
                  >
                    {activeAlertsCount}
                  </span>
                )}
              </>
            )}
          </NavLink>
        );
      })}
    </nav>
  );

  return (
    <div className="flex min-h-screen bg-[#F4F7F5] text-[#0F172A]">
      {/* Desktop Sidebar */}
      <aside className="hidden w-64 shrink-0 flex-col border-r border-[#E2E8E5] bg-white lg:flex">
        <div className="flex h-16 items-center gap-3 border-b border-[#E2E8E5] px-5">
          <div className="flex h-9 w-9 items-center justify-center rounded-lg bg-[#047857] text-white shadow-xs">
            <Cpu className="h-5 w-5" />
          </div>
          <div>
            <div className="text-sm font-extrabold tracking-tight text-slate-900">
              MESPLATFORM
            </div>
            <div className="text-[10px] font-semibold uppercase tracking-widest text-[#047857]">
              Enterprise MES / SCADA
            </div>
          </div>
        </div>

        {renderSidebarLinks()}

        <div className="border-t border-[#E2E8E5] p-4">
          <div className="rounded-lg border border-[#E2E8E5] bg-[#F4F7F5] p-3 text-xs">
            <div className="flex items-center justify-between text-slate-600">
              <span className="font-medium">SignalR Hub</span>
              <span
                className={`font-mono text-[11px] font-semibold ${
                  connectionState === 'Connected'
                    ? 'text-emerald-700'
                    : connectionState === 'Reconnecting'
                      ? 'text-amber-700'
                      : 'text-red-700'
                }`}
              >
                {connectionState}
              </span>
            </div>
            <div className="mt-1.5 flex items-center justify-between text-[11px] text-slate-500">
              <span>Son Telemetri</span>
              <span className="font-mono tabular-nums font-medium text-slate-700">
                {lastEventAt
                  ? new Date(lastEventAt).toLocaleTimeString('tr-TR')
                  : '—'}
              </span>
            </div>
          </div>
        </div>
      </aside>

      {/* Mobile Drawer */}
      {mobileMenuOpen && (
        <div className="fixed inset-0 z-40 flex lg:hidden">
          <div
            className="fixed inset-0 bg-slate-900/35 backdrop-blur-xs"
            onClick={() => setMobileMenuOpen(false)}
          />
          <aside className="relative z-50 flex w-64 flex-col border-r border-[#E2E8E5] bg-white shadow-xl">
            <div className="flex h-16 items-center justify-between border-b border-[#E2E8E5] px-5">
              <div className="flex items-center gap-2.5">
                <div className="flex h-8 w-8 items-center justify-center rounded-lg bg-[#047857] text-white">
                  <Cpu className="h-4 w-4" />
                </div>
                <span className="text-sm font-extrabold tracking-tight text-slate-900">
                  MESPLATFORM
                </span>
              </div>
              <button
                type="button"
                onClick={() => setMobileMenuOpen(false)}
                className="rounded-lg p-1.5 text-slate-500 transition hover:bg-slate-100 hover:text-slate-900"
              >
                <X className="h-5 w-5" />
              </button>
            </div>
            {renderSidebarLinks(() => setMobileMenuOpen(false))}
          </aside>
        </div>
      )}

      {/* Main Content */}
      <div className="flex min-w-0 flex-1 flex-col">
        <header className="sticky top-0 z-30 flex h-16 shrink-0 items-center justify-between border-b border-[#E2E8E5] bg-white/90 px-4 backdrop-blur-md lg:px-6">
          <div className="flex items-center gap-2.5">
            <button
              type="button"
              onClick={() => setMobileMenuOpen(true)}
              className="rounded-lg border border-[#E2E8E5] bg-white p-2 text-slate-600 transition hover:bg-[#F4F7F5] hover:text-slate-900 lg:hidden"
              aria-label="Menüyü aç"
            >
              <Menu className="h-5 w-5" />
            </button>
            <div
              className={`inline-flex items-center gap-2 rounded-full border px-3 py-1 text-xs font-semibold ${signalrBadge.ring}`}
            >
              <span className={`h-2 w-2 rounded-full ${signalrBadge.dot}`} />
              <span>{signalrBadge.label}</span>
            </div>

            {activeAlertsCount > 0 && (
              <Link
                to="/alerts"
                className={`inline-flex items-center gap-1.5 rounded-full border px-2.5 py-1 text-xs font-semibold transition ${
                  criticalAlertsCount > 0
                    ? 'border-red-200 bg-red-50 text-red-700 hover:bg-red-100/80'
                    : 'border-amber-200 bg-amber-50 text-amber-700 hover:bg-amber-100/80'
                }`}
              >
                <Bell className="h-3.5 w-3.5" />
                <span className="font-mono tabular-nums">{activeAlertsCount}</span>
                <span className="hidden sm:inline">Aktif Alarm</span>
              </Link>
            )}
          </div>

          <div className="flex items-center gap-3">
            {user && (
              <div className="flex items-center gap-2.5 rounded-lg border border-[#E2E8E5] bg-[#F8FAF9] py-1 pr-2.5 pl-1.5">
                <div className="flex h-7 w-7 items-center justify-center rounded-md bg-[#047857] text-[11px] font-bold text-white">
                  {userInitials}
                </div>
                <div className="hidden text-left sm:block">
                  <div className="text-xs font-semibold leading-tight text-slate-900">
                    {user.fullName}
                  </div>
                  <div className="text-[11px] leading-tight text-slate-500">
                    @{user.username}
                    {user.assignedProductionLineName
                      ? ` · ${user.assignedProductionLineName}`
                      : ''}
                  </div>
                </div>
                <span
                  className={`rounded-md border px-2 py-0.5 text-[11px] font-semibold ${roleBadge.className}`}
                >
                  {roleBadge.label}
                </span>
              </div>
            )}
            <button
              type="button"
              onClick={() => void handleLogout()}
              className="inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8E5] bg-white px-3 py-1.5 text-xs font-semibold text-slate-700 shadow-[0_1px_2px_rgba(15,23,42,0.04)] transition hover:border-red-200 hover:bg-red-50 hover:text-red-700"
            >
              <LogOut className="h-3.5 w-3.5" />
              <span className="hidden sm:inline">Çıkış</span>
            </button>
          </div>
        </header>

        <main className="flex-1 p-4 lg:p-6">
          <Outlet />
        </main>
      </div>
    </div>
  );
}
