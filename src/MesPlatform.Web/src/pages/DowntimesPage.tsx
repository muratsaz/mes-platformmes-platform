import { useEffect, useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import {
  AlertTriangle,
  Calendar,
  Clock,
  ExternalLink,
  RefreshCw,
  Tag,
  Timer,
  X,
} from 'lucide-react';
import { downtimesApi, machinesApi } from '../api/endpoints';
import { AssignDowntimeReasonModal } from '../components/AssignDowntimeReasonModal';
import type { DowntimeEventDto } from '../types/mes';

type DowntimeFilterMode = 'ALL' | 'OPEN_ONLY' | 'UNASSIGNED_ONLY';

function formatDurationHms(totalSeconds: number): string {
  const safe = Math.max(0, Math.floor(totalSeconds));
  const hrs = Math.floor(safe / 3600);
  const mins = Math.floor((safe % 3600) / 60);
  const secs = safe % 60;
  const pad = (n: number) => String(n).padStart(2, '0');
  if (hrs > 0) return `${pad(hrs)}:${pad(mins)}:${pad(secs)}`;
  return `${pad(mins)}:${pad(secs)}`;
}

function formatTotalDurationSummary(totalSeconds: number): string {
  const safe = Math.max(0, Math.floor(totalSeconds));
  const hrs = Math.floor(safe / 3600);
  const mins = Math.floor((safe % 3600) / 60);
  if (hrs > 0) return `${hrs} sa ${mins} dk`;
  if (mins > 0) return `${mins} dk`;
  return `${safe} sn`;
}

export function DowntimesPage() {
  const [selectedMachineId, setSelectedMachineId] = useState<number | undefined>(undefined);
  const [filterMode, setFilterMode] = useState<DowntimeFilterMode>('ALL');
  const [fromDate, setFromDate] = useState('');
  const [toDate, setToDate] = useState('');
  const [assigningDowntime, setAssigningDowntime] = useState<DowntimeEventDto | null>(null);
  const [nowTick, setNowTick] = useState(() => Date.now());

  useEffect(() => {
    const timer = window.setInterval(() => setNowTick(Date.now()), 1000);
    return () => window.clearInterval(timer);
  }, []);

  const fromUtc = useMemo(
    () => (fromDate ? new Date(`${fromDate}T00:00:00`).toISOString() : undefined),
    [fromDate],
  );

  const toUtc = useMemo(
    () => (toDate ? new Date(`${toDate}T23:59:59`).toISOString() : undefined),
    [toDate],
  );

  const { data: machines = [] } = useQuery({
    queryKey: ['machines'],
    queryFn: () => machinesApi.getAll(),
    staleTime: 60000,
  });

  const {
    data: downtimes = [],
    isLoading,
    isFetching,
    refetch,
  } = useQuery({
    queryKey: [
      'downtimes',
      {
        machineId: selectedMachineId,
        onlyOpen: filterMode === 'OPEN_ONLY' ? true : undefined,
        fromUtc,
        toUtc,
      },
    ],
    queryFn: () =>
      downtimesApi.getAll({
        machineId: selectedMachineId,
        onlyOpen: filterMode === 'OPEN_ONLY' ? true : undefined,
        fromUtc,
        toUtc,
      }),
    refetchInterval: 20000,
  });

  const visibleDowntimes = useMemo(() => {
    if (filterMode === 'UNASSIGNED_ONLY') {
      return downtimes.filter((d) => d.downtimeReasonId === null);
    }
    return downtimes;
  }, [downtimes, filterMode]);

  const summaryStats = useMemo(() => {
    let openCount = 0;
    let unassignedCount = 0;
    let unplannedSeconds = 0;

    for (const dt of downtimes) {
      if (dt.isOpen) openCount += 1;
      if (dt.downtimeReasonId === null) unassignedCount += 1;
      if (dt.isPlanned !== true) {
        const dur = dt.isOpen
          ? Math.max(
              dt.durationSeconds,
              Math.floor((nowTick - new Date(dt.startedAtUtc).getTime()) / 1000),
            )
          : dt.durationSeconds;
        unplannedSeconds += dur;
      }
    }

    return {
      total: downtimes.length,
      openCount,
      unassignedCount,
      unplannedSeconds,
    };
  }, [downtimes, nowTick]);

  const hasActiveFilters = Boolean(
    selectedMachineId || filterMode !== 'ALL' || fromDate || toDate,
  );

  const clearFilters = () => {
    setSelectedMachineId(undefined);
    setFilterMode('ALL');
    setFromDate('');
    setToDate('');
  };

  return (
    <div className="space-y-6">
      {/* Header */}
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-xl font-bold tracking-tight text-slate-900">
            Duruş Yönetimi
          </h1>
          <p className="mt-0.5 text-xs text-slate-500">
            Açık ve geçmiş makine duruşlarının takibi, neden sınıflandırması ve operatör notları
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

      {/* 4 White KPI Cards */}
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <div className="rounded-xl border border-[#E2E8E5] bg-white p-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
          <div className="flex items-center justify-between">
            <span className="text-xs font-semibold uppercase tracking-wider text-slate-500">
              Toplam Duruş
            </span>
            <Clock className="h-4 w-4 text-[#047857]" />
          </div>
          <div className="font-mono tabular-nums mt-2 text-3xl font-bold text-slate-900">
            {isLoading ? '—' : summaryStats.total}
          </div>
          <div className="mt-1 text-[11px] text-slate-500">Seçili aralıktaki kayıtlar</div>
        </div>

        <div
          className={`rounded-xl border p-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)] ${
            summaryStats.openCount > 0
              ? 'border-red-200 bg-white'
              : 'border-[#E2E8E5] bg-white'
          }`}
        >
          <div className="flex items-center justify-between">
            <span className="text-xs font-semibold uppercase tracking-wider text-slate-500">
              Açık Duruşlar
            </span>
            {summaryStats.openCount > 0 ? (
              <span className="h-2.5 w-2.5 rounded-full bg-[#DC2626] animate-pulse" />
            ) : (
              <span className="h-2.5 w-2.5 rounded-full bg-[#059669]" />
            )}
          </div>
          <div
            className={`font-mono tabular-nums mt-2 text-3xl font-bold ${
              summaryStats.openCount > 0 ? 'text-red-700' : 'text-emerald-700'
            }`}
          >
            {isLoading ? '—' : summaryStats.openCount}
          </div>
          <div className="mt-1 text-[11px] text-slate-500">
            Şu an devam eden makine duruşları
          </div>
        </div>

        <div
          className={`rounded-xl border p-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)] ${
            summaryStats.unassignedCount > 0
              ? 'border-amber-200 bg-white'
              : 'border-[#E2E8E5] bg-white'
          }`}
        >
          <div className="flex items-center justify-between">
            <span className="text-xs font-semibold uppercase tracking-wider text-slate-500">
              Nedeni Atanmamış
            </span>
            <AlertTriangle
              className={`h-4 w-4 ${
                summaryStats.unassignedCount > 0 ? 'text-amber-600' : 'text-slate-400'
              }`}
            />
          </div>
          <div
            className={`font-mono tabular-nums mt-2 text-3xl font-bold ${
              summaryStats.unassignedCount > 0 ? 'text-amber-700' : 'text-slate-900'
            }`}
          >
            {isLoading ? '—' : summaryStats.unassignedCount}
          </div>
          <div className="mt-1 text-[11px] text-slate-500">
            Operatör sınıflandırması bekliyor
          </div>
        </div>

        <div className="rounded-xl border border-[#E2E8E5] bg-white p-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
          <div className="flex items-center justify-between">
            <span className="text-xs font-semibold uppercase tracking-wider text-slate-500">
              Toplam Plansız Süre
            </span>
            <Timer className="h-4 w-4 text-red-600" />
          </div>
          <div className="font-mono tabular-nums mt-2 text-2xl font-bold text-slate-900">
            {isLoading ? '—' : formatTotalDurationSummary(summaryStats.unplannedSeconds)}
          </div>
          <div className="mt-1 text-[11px] text-slate-500">
            Planlı duruşlar hariç kayıp süre
          </div>
        </div>
      </div>

      {/* Filters Toolbar */}
      <div className="flex flex-col gap-3 rounded-xl border border-[#E2E8E5] bg-white p-3.5 shadow-[0_1px_2px_rgba(15,23,42,0.04)] xl:flex-row xl:items-center xl:justify-between">
        <div className="flex flex-wrap items-center gap-2.5">
          {/* Machine Select */}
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

          {/* Status Toggle */}
          <div className="flex flex-wrap items-center gap-1 rounded-lg border border-[#E2E8E5] bg-[#F4F7F5] p-1">
            {(
              [
                { key: 'ALL', label: 'Tümü' },
                { key: 'OPEN_ONLY', label: 'Yalnızca Açık' },
                { key: 'UNASSIGNED_ONLY', label: 'Yalnızca Nedeni Boş' },
              ] as const
            ).map((opt) => (
              <button
                key={opt.key}
                type="button"
                onClick={() => setFilterMode(opt.key)}
                className={`rounded-md px-2.5 py-1 text-xs font-semibold transition ${
                  filterMode === opt.key
                    ? 'bg-[#047857] text-white shadow-xs'
                    : 'text-slate-600 hover:bg-white hover:text-slate-900'
                }`}
              >
                {opt.label}
              </button>
            ))}
          </div>
        </div>

        {/* Date Range + Reset */}
        <div className="flex flex-wrap items-center gap-2">
          <div className="flex items-center gap-1.5 rounded-lg border border-slate-300 bg-white px-2.5 py-1 text-xs text-slate-700">
            <Calendar className="h-3.5 w-3.5 text-slate-400" />
            <input
              type="date"
              value={fromDate}
              onChange={(e) => setFromDate(e.target.value)}
              aria-label="Başlangıç Tarihi"
              className="bg-transparent font-mono text-xs text-slate-800 focus:outline-none"
            />
            <span className="text-slate-400">—</span>
            <input
              type="date"
              value={toDate}
              onChange={(e) => setToDate(e.target.value)}
              aria-label="Bitiş Tarihi"
              className="bg-transparent font-mono text-xs text-slate-800 focus:outline-none"
            />
          </div>

          {hasActiveFilters && (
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

      {/* Enterprise Data Table */}
      <div className="overflow-hidden rounded-xl border border-[#E2E8E5] bg-white shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
        <div className="overflow-x-auto">
          <table className="w-full min-w-[980px] border-collapse text-left text-xs">
            <thead>
              <tr className="border-b border-[#E2E8E5] bg-[#F8FAF9] text-[11px] font-semibold uppercase tracking-wider text-slate-500">
                <th className="px-4 py-3">Makine</th>
                <th className="px-4 py-3">Başlangıç</th>
                <th className="px-4 py-3">Bitiş / Canlı Süre</th>
                <th className="px-4 py-3">İş Emri</th>
                <th className="px-4 py-3">Vardiya</th>
                <th className="px-4 py-3">Duruş Nedeni</th>
                <th className="px-4 py-3">Not</th>
                <th className="px-4 py-3">Atayan</th>
                <th className="px-4 py-3 text-right">İşlem</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-[#E2E8E5]">
              {isLoading ? (
                Array.from({ length: 6 }).map((_, idx) => (
                  <tr key={idx}>
                    <td colSpan={9} className="px-4 py-3">
                      <div className="h-7 animate-pulse rounded bg-[#F4F7F5]" />
                    </td>
                  </tr>
                ))
              ) : visibleDowntimes.length === 0 ? (
                <tr>
                  <td
                    colSpan={9}
                    className="px-4 py-12 text-center text-sm text-slate-500"
                  >
                    Seçilen filtrelere uygun duruş kaydı bulunamadı.
                  </td>
                </tr>
              ) : (
                visibleDowntimes.map((dt) => {
                  const liveDuration = dt.isOpen
                    ? Math.max(
                        dt.durationSeconds,
                        Math.floor(
                          (nowTick - new Date(dt.startedAtUtc).getTime()) / 1000,
                        ),
                      )
                    : dt.durationSeconds;

                  return (
                    <tr
                      key={dt.id}
                      className={`odd:bg-white even:bg-[#EBF2EE] hover:bg-emerald-50/80 transition-colors border-l-[3px] ${
                        dt.isOpen ? 'border-l-red-500' : 'border-l-transparent'
                      }`}
                    >
                      {/* Machine */}
                      <td className="px-4 py-3">
                        <Link
                          to={`/machines/${dt.machineId}`}
                          className="group inline-flex flex-col"
                        >
                          <span className="inline-flex items-center gap-1 font-mono font-bold text-[#047857] group-hover:text-[#065F46]">
                            {dt.machineCode}
                            <ExternalLink className="h-3 w-3 opacity-60 transition group-hover:opacity-100" />
                          </span>
                          <span className="text-[11px] text-slate-500">
                            {dt.machineName}
                          </span>
                        </Link>
                      </td>

                      {/* Started At */}
                      <td className="font-mono tabular-nums px-4 py-3 text-slate-700">
                        {new Date(dt.startedAtUtc).toLocaleString('tr-TR', {
                          day: '2-digit',
                          month: '2-digit',
                          year: 'numeric',
                          hour: '2-digit',
                          minute: '2-digit',
                          second: '2-digit',
                        })}
                      </td>

                      {/* Ended / Live Duration */}
                      <td className="px-4 py-3">
                        {dt.isOpen ? (
                          <div className="flex flex-col items-start gap-1">
                            <span className="inline-flex items-center gap-1.5 rounded-full border border-red-200 bg-red-50 px-2.5 py-0.5 text-[11px] font-semibold text-red-700">
                              <span className="h-1.5 w-1.5 rounded-full bg-[#DC2626] animate-pulse" />
                              <span className="font-mono tabular-nums">
                                {formatDurationHms(liveDuration)}
                              </span>
                            </span>
                            <span className="text-[10px] font-medium text-red-600">
                              Devam ediyor
                            </span>
                          </div>
                        ) : (
                          <div className="space-y-0.5">
                            <div className="font-mono tabular-nums font-semibold text-slate-900">
                              {formatDurationHms(liveDuration)}
                            </div>
                            {dt.endedAtUtc && (
                              <div className="font-mono tabular-nums text-[10px] text-slate-500">
                                Bitiş:{' '}
                                {new Date(dt.endedAtUtc).toLocaleTimeString('tr-TR')}
                              </div>
                            )}
                          </div>
                        )}
                      </td>

                      {/* Work Order */}
                      <td className="px-4 py-3">
                        {dt.workOrderNumber ? (
                          <span className="font-mono font-medium text-slate-800">
                            {dt.workOrderNumber}
                          </span>
                        ) : (
                          <span className="text-slate-400">—</span>
                        )}
                      </td>

                      {/* Shift */}
                      <td className="px-4 py-3 text-slate-700">
                        {dt.shiftName ?? <span className="text-slate-400">—</span>}
                      </td>

                      {/* Reason */}
                      <td className="px-4 py-3">
                        {dt.downtimeReasonName ? (
                          <div className="flex flex-col items-start gap-1">
                            <span
                              className={`rounded border px-1.5 py-0.5 text-[10px] font-semibold ${
                                dt.isPlanned
                                  ? 'border-sky-200 bg-sky-50 text-sky-700'
                                  : 'border-red-200 bg-red-50 text-red-700'
                              }`}
                            >
                              {dt.isPlanned ? 'Planlı' : 'Plansız'}
                            </span>
                            <span className="font-semibold text-slate-800">
                              {dt.downtimeReasonCode ? `[${dt.downtimeReasonCode}] ` : ''}
                              {dt.downtimeReasonName}
                            </span>
                          </div>
                        ) : (
                          <span className="inline-flex items-center gap-1 rounded-md border border-amber-200 bg-amber-50 px-2 py-0.5 text-[11px] font-semibold text-amber-700">
                            <AlertTriangle className="h-3 w-3" />
                            Atanmadı
                          </span>
                        )}
                      </td>

                      {/* Notes */}
                      <td className="max-w-[200px] px-4 py-3 text-slate-600">
                        {dt.notes ? (
                          <span className="line-clamp-2" title={dt.notes}>
                            {dt.notes}
                          </span>
                        ) : (
                          <span className="text-slate-400">—</span>
                        )}
                      </td>

                      {/* Assigned By */}
                      <td className="px-4 py-3 text-slate-600">
                        {dt.assignedByUsername ? (
                          <span className="font-mono text-[11px] text-slate-700">
                            @{dt.assignedByUsername}
                          </span>
                        ) : (
                          <span className="text-slate-400">—</span>
                        )}
                      </td>

                      {/* Action */}
                      <td className="px-4 py-3 text-right">
                        <button
                          type="button"
                          onClick={() => setAssigningDowntime(dt)}
                          className={`inline-flex items-center gap-1.5 rounded-lg border px-2.5 py-1.5 text-xs font-semibold transition ${
                            dt.downtimeReasonId
                              ? 'border-[#E2E8E5] bg-white text-slate-700 hover:border-[#047857]/40 hover:bg-[#ECFDF5] hover:text-[#065F46]'
                              : 'border-amber-300 bg-amber-50 text-amber-800 hover:bg-amber-100'
                          }`}
                        >
                          <Tag className="h-3.5 w-3.5" />
                          {dt.downtimeReasonId ? 'Düzenle' : 'Neden Ata'}
                        </button>
                      </td>
                    </tr>
                  );
                })
              )}
            </tbody>
          </table>
        </div>
      </div>

      {/* Assign Downtime Reason Modal */}
      <AssignDowntimeReasonModal
        downtime={assigningDowntime}
        onClose={() => setAssigningDowntime(null)}
      />
    </div>
  );
}
