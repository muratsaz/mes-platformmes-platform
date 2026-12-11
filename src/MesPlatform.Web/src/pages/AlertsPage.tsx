import { useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertOctagon,
  AlertTriangle,
  Bell,
  Check,
  CheckCheck,
  CheckCircle2,
  ExternalLink,
  Info,
  Loader2,
  RefreshCw,
  ShieldAlert,
  X,
} from 'lucide-react';
import { alertsApi, machinesApi } from '../api/endpoints';
import { useToast } from '../components/ToastContext';
import type { AlertDto, AlertSeverity, AlertStatus } from '../types/mes';

function SeverityBadge({ severity }: { severity: AlertSeverity }) {
  if (severity === 'Critical') {
    return (
      <span className="inline-flex items-center gap-1.5 rounded-md border border-red-200 bg-red-50 px-2 py-0.5 text-[11px] font-semibold text-red-700">
        <span className="h-1.5 w-1.5 rounded-full bg-[#DC2626] animate-pulse" />
        Kritik
      </span>
    );
  }
  if (severity === 'Warning') {
    return (
      <span className="inline-flex items-center gap-1 rounded-md border border-amber-200 bg-amber-50 px-2 py-0.5 text-[11px] font-semibold text-amber-700">
        <AlertTriangle className="h-3 w-3" />
        Uyarı
      </span>
    );
  }
  return (
    <span className="inline-flex items-center gap-1 rounded-md border border-sky-200 bg-sky-50 px-2 py-0.5 text-[11px] font-semibold text-sky-700">
      <Info className="h-3 w-3" />
      Bilgi
    </span>
  );
}

function StatusBadge({ status }: { status: AlertStatus }) {
  if (status === 'Active') {
    return (
      <span className="inline-flex items-center gap-1 rounded-full border border-red-200 bg-red-50 px-2.5 py-0.5 text-[11px] font-semibold text-red-700">
        <span className="h-1.5 w-1.5 rounded-full bg-[#DC2626] animate-pulse" />
        Aktif
      </span>
    );
  }
  if (status === 'Acknowledged') {
    return (
      <span className="inline-flex items-center gap-1 rounded-full border border-amber-200 bg-amber-50 px-2.5 py-0.5 text-[11px] font-semibold text-amber-700">
        Onaylandı
      </span>
    );
  }
  return (
    <span className="inline-flex items-center gap-1 rounded-full border border-emerald-200 bg-emerald-50 px-2.5 py-0.5 text-[11px] font-semibold text-emerald-700">
      Çözüldü
    </span>
  );
}

export function AlertsPage() {
  const queryClient = useQueryClient();
  const { addToast } = useToast();

  const [severityFilter, setSeverityFilter] = useState<AlertSeverity | 'ALL'>('ALL');
  const [statusFilter, setStatusFilter] = useState<AlertStatus | 'ALL'>('ALL');
  const [selectedMachineId, setSelectedMachineId] = useState<number | undefined>(undefined);
  const [busyAction, setBusyAction] = useState<{
    id: number;
    type: 'ack' | 'resolve';
  } | null>(null);

  const { data: machines = [] } = useQuery({
    queryKey: ['machines'],
    queryFn: () => machinesApi.getAll(),
    staleTime: 60000,
  });

  const { data: allAlerts = [], isLoading: summaryLoading } = useQuery({
    queryKey: ['alerts', 'all-summary'],
    queryFn: () => alertsApi.getAll(),
    refetchInterval: 20000,
  });

  const {
    data: filteredAlerts = [],
    isLoading: tableLoading,
    isFetching,
    refetch,
  } = useQuery({
    queryKey: [
      'alerts',
      {
        machineId: selectedMachineId,
        severity: severityFilter === 'ALL' ? undefined : severityFilter,
        status: statusFilter === 'ALL' ? undefined : statusFilter,
      },
    ],
    queryFn: () =>
      alertsApi.getAll({
        machineId: selectedMachineId,
        severity: severityFilter === 'ALL' ? undefined : severityFilter,
        status: statusFilter === 'ALL' ? undefined : statusFilter,
      }),
    refetchInterval: 20000,
  });

  const summary = useMemo(() => {
    let active = 0;
    let criticalActive = 0;
    let acknowledged = 0;
    let resolved = 0;

    for (const a of allAlerts) {
      if (a.status === 'Active') {
        active += 1;
        if (a.severity === 'Critical') criticalActive += 1;
      } else if (a.status === 'Acknowledged') {
        acknowledged += 1;
      } else if (a.status === 'Resolved') {
        resolved += 1;
      }
    }

    return {
      total: allAlerts.length,
      active,
      criticalActive,
      acknowledged,
      resolved,
    };
  }, [allAlerts]);

  const updateAlertInCaches = (updated: AlertDto) => {
    queryClient.setQueriesData<AlertDto[]>({ queryKey: ['alerts'] }, (existing) => {
      if (!existing) return existing;
      return existing.map((item) => (item.id === updated.id ? updated : item));
    });
    void queryClient.invalidateQueries({ queryKey: ['alerts'] });
    void queryClient.invalidateQueries({ queryKey: ['dashboard', 'summary'] });
  };

  const acknowledgeMutation = useMutation({
    mutationFn: (alertId: number) => alertsApi.acknowledge(alertId),
    onMutate: (alertId) => setBusyAction({ id: alertId, type: 'ack' }),
    onSuccess: (updated) => {
      updateAlertInCaches(updated);
      addToast({
        variant: 'info',
        title: 'Alarm Onaylandı',
        message: `[${updated.machineCode}] ${updated.title}`,
      });
    },
    onError: () => {
      addToast({
        variant: 'critical',
        title: 'Onaylama Başarısız',
        message: 'Alarm onaylanırken bir hata oluştu.',
      });
    },
    onSettled: () => setBusyAction(null),
  });

  const resolveMutation = useMutation({
    mutationFn: (alertId: number) => alertsApi.resolve(alertId),
    onMutate: (alertId) => setBusyAction({ id: alertId, type: 'resolve' }),
    onSuccess: (updated) => {
      updateAlertInCaches(updated);
      addToast({
        variant: 'success',
        title: 'Alarm Çözüldü',
        message: `[${updated.machineCode}] ${updated.title} kapatıldı.`,
      });
    },
    onError: () => {
      addToast({
        variant: 'critical',
        title: 'Çözme Başarısız',
        message: 'Alarm çözüldü olarak işaretlenemedi.',
      });
    },
    onSettled: () => setBusyAction(null),
  });

  const hasFilters =
    severityFilter !== 'ALL' || statusFilter !== 'ALL' || Boolean(selectedMachineId);

  const clearFilters = () => {
    setSeverityFilter('ALL');
    setStatusFilter('ALL');
    setSelectedMachineId(undefined);
  };

  return (
    <div className="space-y-6">
      {/* Header */}
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-xl font-bold tracking-tight text-slate-900">
            Alarm Merkezi
          </h1>
          <p className="mt-0.5 text-xs text-slate-500">
            Gerçek zamanlı makine alarmları, eşik ihlalleri ve tek tıkla onaylama / kapatma yönetimi
          </p>
        </div>
        <button
          type="button"
          onClick={() => void refetch()}
          className="inline-flex items-center gap-2 rounded-lg border border-[#E2E8E5] bg-white px-3.5 py-2 text-xs font-semibold text-slate-700 shadow-[0_1px_2px_rgba(15,23,42,0.04)] transition hover:border-[#047857]/40 hover:bg-[#ECFDF5]/60 hover:text-[#065F46]"
        >
          <RefreshCw
            className={`h-3.5 w-3.5 ${isFetching ? 'animate-spin text-[#047857]' : 'text-slate-500'}`}
          />
          <span>Yenile</span>
        </button>
      </div>

      {/* 5 White KPI Cards */}
      <div className="grid grid-cols-2 gap-3.5 md:grid-cols-3 xl:grid-cols-5">
        <div className="rounded-xl border border-[#E2E8E5] bg-white p-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
          <div className="flex items-center justify-between">
            <span className="text-[11px] font-semibold uppercase tracking-wider text-slate-500">
              Toplam Alarm
            </span>
            <Bell className="h-4 w-4 text-slate-400" />
          </div>
          <div className="font-mono tabular-nums mt-2 text-2xl font-bold text-slate-900">
            {summaryLoading ? '—' : summary.total}
          </div>
        </div>

        <div
          className={`rounded-xl border p-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)] ${
            summary.active > 0 ? 'border-amber-200 bg-white' : 'border-[#E2E8E5] bg-white'
          }`}
        >
          <div className="flex items-center justify-between">
            <span className="text-[11px] font-semibold uppercase tracking-wider text-slate-500">
              Aktif (Bekleyen)
            </span>
            <ShieldAlert className="h-4 w-4 text-amber-600" />
          </div>
          <div
            className={`font-mono tabular-nums mt-2 text-2xl font-bold ${
              summary.active > 0 ? 'text-amber-700' : 'text-slate-900'
            }`}
          >
            {summaryLoading ? '—' : summary.active}
          </div>
        </div>

        <div
          className={`rounded-xl border p-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)] ${
            summary.criticalActive > 0
              ? 'border-red-200 bg-white'
              : 'border-[#E2E8E5] bg-white'
          }`}
        >
          <div className="flex items-center justify-between">
            <span className="text-[11px] font-semibold uppercase tracking-wider text-slate-500">
              Kritik Aktif
            </span>
            <AlertOctagon
              className={`h-4 w-4 ${
                summary.criticalActive > 0
                  ? 'text-red-600 animate-pulse'
                  : 'text-slate-400'
              }`}
            />
          </div>
          <div
            className={`font-mono tabular-nums mt-2 text-2xl font-bold ${
              summary.criticalActive > 0 ? 'text-red-700' : 'text-slate-900'
            }`}
          >
            {summaryLoading ? '—' : summary.criticalActive}
          </div>
        </div>

        <div className="rounded-xl border border-[#E2E8E5] bg-white p-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
          <div className="flex items-center justify-between">
            <span className="text-[11px] font-semibold uppercase tracking-wider text-slate-500">
              Onaylanmış
            </span>
            <Check className="h-4 w-4 text-sky-600" />
          </div>
          <div className="font-mono tabular-nums mt-2 text-2xl font-bold text-sky-700">
            {summaryLoading ? '—' : summary.acknowledged}
          </div>
        </div>

        <div className="col-span-2 rounded-xl border border-[#E2E8E5] bg-white p-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)] md:col-span-1">
          <div className="flex items-center justify-between">
            <span className="text-[11px] font-semibold uppercase tracking-wider text-slate-500">
              Çözülmüş
            </span>
            <CheckCircle2 className="h-4 w-4 text-emerald-600" />
          </div>
          <div className="font-mono tabular-nums mt-2 text-2xl font-bold text-emerald-700">
            {summaryLoading ? '—' : summary.resolved}
          </div>
        </div>
      </div>

      {/* Filters Toolbar */}
      <div className="flex flex-col gap-3 rounded-xl border border-[#E2E8E5] bg-white p-3.5 shadow-[0_1px_2px_rgba(15,23,42,0.04)] xl:flex-row xl:items-center xl:justify-between">
        <div className="flex flex-wrap items-center gap-2.5">
          {/* Severity Pills */}
          <div className="flex flex-wrap items-center gap-1 rounded-lg border border-[#E2E8E5] bg-[#F4F7F5] p-1">
            <span className="px-2 text-[10px] font-semibold uppercase tracking-wider text-slate-500">
              Önem:
            </span>
            {(
              [
                { key: 'ALL', label: 'Tümü' },
                { key: 'Critical', label: 'Kritik' },
                { key: 'Warning', label: 'Uyarı' },
                { key: 'Info', label: 'Bilgi' },
              ] as const
            ).map((opt) => (
              <button
                key={opt.key}
                type="button"
                onClick={() => setSeverityFilter(opt.key)}
                className={`rounded-md px-2.5 py-1 text-xs font-semibold transition ${
                  severityFilter === opt.key
                    ? 'bg-[#047857] text-white shadow-xs'
                    : 'text-slate-600 hover:bg-white hover:text-slate-900'
                }`}
              >
                {opt.label}
              </button>
            ))}
          </div>

          {/* Status Pills */}
          <div className="flex flex-wrap items-center gap-1 rounded-lg border border-[#E2E8E5] bg-[#F4F7F5] p-1">
            <span className="px-2 text-[10px] font-semibold uppercase tracking-wider text-slate-500">
              Durum:
            </span>
            {(
              [
                { key: 'ALL', label: 'Tümü' },
                { key: 'Active', label: 'Aktif' },
                { key: 'Acknowledged', label: 'Onaylandı' },
                { key: 'Resolved', label: 'Çözüldü' },
              ] as const
            ).map((opt) => (
              <button
                key={opt.key}
                type="button"
                onClick={() => setStatusFilter(opt.key)}
                className={`rounded-md px-2.5 py-1 text-xs font-semibold transition ${
                  statusFilter === opt.key
                    ? 'bg-[#047857] text-white shadow-xs'
                    : 'text-slate-600 hover:bg-white hover:text-slate-900'
                }`}
              >
                {opt.label}
              </button>
            ))}
          </div>
        </div>

        {/* Machine Select + Clear */}
        <div className="flex flex-wrap items-center gap-2">
          <select
            value={selectedMachineId ?? ''}
            onChange={(e) =>
              setSelectedMachineId(e.target.value ? Number(e.target.value) : undefined)
            }
            aria-label="Makine Filtresi"
            className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-xs font-medium text-slate-700 transition focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20 focus:outline-none"
          >
            <option value="">Tüm Makineler</option>
            {machines.map((m) => (
              <option key={m.id} value={m.id}>
                {m.code} — {m.name}
              </option>
            ))}
          </select>

          {hasFilters && (
            <button
              type="button"
              onClick={clearFilters}
              className="inline-flex items-center gap-1 rounded-lg border border-[#E2E8E5] bg-white px-2.5 py-1.5 text-xs font-semibold text-slate-600 transition hover:border-red-200 hover:bg-red-50 hover:text-red-700"
            >
              <X className="h-3.5 w-3.5" />
              Temizle
            </button>
          )}
        </div>
      </div>

      {/* Real-time Alerts Table */}
      <div className="overflow-hidden rounded-xl border border-[#E2E8E5] bg-white shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
        <div className="overflow-x-auto">
          <table className="w-full min-w-[1060px] border-collapse text-left text-xs">
            <thead>
              <tr className="border-b border-[#E2E8E5] bg-[#F8FAF9] text-[11px] font-semibold uppercase tracking-wider text-slate-500">
                <th className="px-4 py-3">Önem</th>
                <th className="px-4 py-3">Durum</th>
                <th className="px-4 py-3">Makine / Hat</th>
                <th className="px-4 py-3">Alarm Başlığı &amp; Mesajı</th>
                <th className="px-4 py-3">Değer / Eşik</th>
                <th className="px-4 py-3">Oluşturulma</th>
                <th className="px-4 py-3">Onaylayan / Çözen</th>
                <th className="px-4 py-3 text-right">Aksiyonlar</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-[#E2E8E5]">
              {tableLoading ? (
                Array.from({ length: 6 }).map((_, idx) => (
                  <tr key={idx}>
                    <td colSpan={8} className="px-4 py-3">
                      <div className="h-8 animate-pulse rounded bg-[#F4F7F5]" />
                    </td>
                  </tr>
                ))
              ) : filteredAlerts.length === 0 ? (
                <tr>
                  <td
                    colSpan={8}
                    className="px-4 py-12 text-center text-sm text-slate-500"
                  >
                    Seçilen filtrelere uygun alarm kaydı bulunamadı.
                  </td>
                </tr>
              ) : (
                filteredAlerts.map((alert, idx) => {
                  const isAckBusy =
                    busyAction?.id === alert.id && busyAction.type === 'ack';
                  const isResolveBusy =
                    busyAction?.id === alert.id && busyAction.type === 'resolve';
                  const isRowBusy = busyAction?.id === alert.id;
                  const isZebraDark = idx % 2 === 1;
                  const isActiveCritical =
                    alert.status === 'Active' && alert.severity === 'Critical';

                  return (
                    <tr
                      key={alert.id}
                      className={`transition-colors hover:bg-[#DCE7DF]/70 ${
                        isZebraDark ? 'bg-[#E8EFEA]' : 'bg-white'
                      } ${isActiveCritical ? 'border-l-4 border-l-red-500' : 'border-l-4 border-l-transparent'}`}
                    >
                      {/* Severity */}
                      <td className="px-4 py-3">
                        <SeverityBadge severity={alert.severity} />
                      </td>

                      {/* Status */}
                      <td className="px-4 py-3">
                        <StatusBadge status={alert.status} />
                      </td>

                      {/* Machine & Line */}
                      <td className="px-4 py-3">
                        <Link
                          to={`/machines/${alert.machineId}`}
                          className="group inline-flex flex-col"
                        >
                          <span className="inline-flex items-center gap-1 font-mono font-bold text-[#047857] group-hover:text-[#065F46]">
                            {alert.machineCode}
                            <ExternalLink className="h-3 w-3 opacity-60 transition group-hover:opacity-100" />
                          </span>
                          <span className="text-[11px] font-medium text-slate-700">
                            {alert.machineName}
                          </span>
                          <span className="text-[10px] text-slate-500">
                            {alert.productionLineName}
                          </span>
                        </Link>
                      </td>

                      {/* Title & Message */}
                      <td className="max-w-xs px-4 py-3">
                        <div className="font-semibold text-slate-900">{alert.title}</div>
                        <p className="mt-0.5 text-[11px] leading-relaxed text-slate-600">
                          {alert.message}
                        </p>
                      </td>

                      {/* Triggered / Threshold */}
                      <td className="font-mono tabular-nums px-4 py-3">
                        {alert.triggeredValue !== null || alert.thresholdValue !== null ? (
                          <div className="space-y-0.5">
                            <div>
                              <span className="font-sans text-slate-500">Ölçülen: </span>
                              <span
                                className={`font-semibold ${
                                  alert.severity === 'Critical'
                                    ? 'text-red-700'
                                    : 'text-amber-700'
                                }`}
                              >
                                {alert.triggeredValue !== null
                                  ? alert.triggeredValue.toFixed(1)
                                  : '—'}
                              </span>
                            </div>
                            <div className="text-[11px] text-slate-500">
                              <span className="font-sans">Eşik: </span>
                              <span className="font-medium text-slate-700">
                                {alert.thresholdValue !== null
                                  ? alert.thresholdValue.toFixed(1)
                                  : '—'}
                              </span>
                            </div>
                          </div>
                        ) : (
                          <span className="text-slate-400">—</span>
                        )}
                      </td>

                      {/* Created At */}
                      <td className="font-mono tabular-nums px-4 py-3 text-slate-700">
                        {new Date(alert.createdAtUtc).toLocaleString('tr-TR', {
                          day: '2-digit',
                          month: '2-digit',
                          year: 'numeric',
                          hour: '2-digit',
                          minute: '2-digit',
                          second: '2-digit',
                        })}
                      </td>

                      {/* Ack / Resolve audit */}
                      <td className="px-4 py-3 text-[11px]">
                        <div className="space-y-1">
                          {alert.acknowledgedByUsername && (
                            <div className="text-amber-800">
                              <span className="text-slate-500">Onay: </span>@
                              {alert.acknowledgedByUsername}
                              {alert.acknowledgedAtUtc && (
                                <span className="font-mono tabular-nums ml-1 text-[10px] text-slate-500">
                                  (
                                  {new Date(alert.acknowledgedAtUtc).toLocaleTimeString(
                                    'tr-TR',
                                    { hour: '2-digit', minute: '2-digit' },
                                  )}
                                  )
                                </span>
                              )}
                            </div>
                          )}
                          {alert.resolvedByUsername && (
                            <div className="text-emerald-800">
                              <span className="text-slate-500">Çözüm: </span>@
                              {alert.resolvedByUsername}
                              {alert.resolvedAtUtc && (
                                <span className="font-mono tabular-nums ml-1 text-[10px] text-slate-500">
                                  (
                                  {new Date(alert.resolvedAtUtc).toLocaleTimeString(
                                    'tr-TR',
                                    { hour: '2-digit', minute: '2-digit' },
                                  )}
                                  )
                                </span>
                              )}
                            </div>
                          )}
                          {!alert.acknowledgedByUsername && !alert.resolvedByUsername && (
                            <span className="text-slate-400">—</span>
                          )}
                        </div>
                      </td>

                      {/* Actions */}
                      <td className="px-4 py-3 text-right">
                        {alert.status === 'Active' ? (
                          <div className="inline-flex items-center justify-end gap-1.5">
                            <button
                              type="button"
                              disabled={isRowBusy}
                              onClick={() => acknowledgeMutation.mutate(alert.id)}
                              className="inline-flex items-center gap-1 rounded-md border border-[#E2E8E5] bg-white px-2.5 py-1.5 text-[11px] font-semibold text-slate-700 transition hover:border-amber-300 hover:bg-amber-50 hover:text-amber-800 disabled:opacity-50"
                            >
                              {isAckBusy ? (
                                <Loader2 className="h-3.5 w-3.5 animate-spin" />
                              ) : (
                                <Check className="h-3.5 w-3.5" />
                              )}
                              Onayla
                            </button>
                            <button
                              type="button"
                              disabled={isRowBusy}
                              onClick={() => resolveMutation.mutate(alert.id)}
                              className="inline-flex items-center gap-1 rounded-md border border-[#A7F3D0] bg-[#ECFDF5] px-2.5 py-1.5 text-[11px] font-semibold text-[#065F46] transition hover:bg-emerald-100 disabled:opacity-50"
                            >
                              {isResolveBusy ? (
                                <Loader2 className="h-3.5 w-3.5 animate-spin" />
                              ) : (
                                <CheckCheck className="h-3.5 w-3.5" />
                              )}
                              Çözüldü
                            </button>
                          </div>
                        ) : alert.status === 'Acknowledged' ? (
                          <button
                            type="button"
                            disabled={isRowBusy}
                            onClick={() => resolveMutation.mutate(alert.id)}
                            className="inline-flex items-center gap-1 rounded-md border border-[#A7F3D0] bg-[#ECFDF5] px-2.5 py-1.5 text-[11px] font-semibold text-[#065F46] transition hover:bg-emerald-100 disabled:opacity-50"
                          >
                            {isResolveBusy ? (
                              <Loader2 className="h-3.5 w-3.5 animate-spin" />
                            ) : (
                              <CheckCheck className="h-3.5 w-3.5" />
                            )}
                            Çözüldü İşaretle
                          </button>
                        ) : (
                          <span className="inline-flex items-center gap-1 text-[11px] font-semibold text-emerald-700">
                            <CheckCircle2 className="h-3.5 w-3.5" />
                            Kapandı
                          </span>
                        )}
                      </td>
                    </tr>
                  );
                })
              )}
            </tbody>
          </table>
        </div>
      </div>
    </div>
  );
}
