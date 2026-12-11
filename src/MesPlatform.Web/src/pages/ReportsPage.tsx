import { useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import {
  Bar,
  BarChart,
  CartesianGrid,
  Legend,
  ReferenceLine,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import {
  BarChart3,
  Clock,
  Download,
  ExternalLink,
  Factory,
  Loader2,
  RefreshCw,
  X,
} from 'lucide-react';
import {
  machinesApi,
  oeeApi,
  plantsApi,
  productionLinesApi,
  reportsApi,
} from '../api/endpoints';
import { getApiErrorMessage } from '../api/client';
import { useToast } from '../components/ToastContext';

function getTodayDateString(): string {
  const now = new Date();
  const y = now.getFullYear();
  const m = String(now.getMonth() + 1).padStart(2, '0');
  const d = String(now.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

function formatDurationMinutes(totalSeconds: number): string {
  const safe = Math.max(0, Math.round(totalSeconds));
  const hrs = Math.floor(safe / 3600);
  const mins = Math.floor((safe % 3600) / 60);
  if (hrs > 0) return `${hrs} sa ${mins} dk`;
  if (mins > 0) return `${mins} dk`;
  return `${safe} sn`;
}

function formatWindowTime(iso: string): string {
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return '—';
  return d.toLocaleTimeString('tr-TR', { hour: '2-digit', minute: '2-digit' });
}

function getOeeBadgeClass(oee: number): string {
  if (oee >= 85) return 'border-emerald-200 bg-emerald-50 text-emerald-700';
  if (oee >= 65) return 'border-amber-200 bg-amber-50 text-amber-700';
  return 'border-red-200 bg-red-50 text-red-700';
}

function getOeeTextColor(oee: number): string {
  if (oee >= 85) return 'text-emerald-700';
  if (oee >= 65) return 'text-amber-700';
  return 'text-red-700';
}

export function ReportsPage() {
  const { addToast } = useToast();

  const [selectedDate, setSelectedDate] = useState<string>(() => getTodayDateString());
  const [selectedPlantId, setSelectedPlantId] = useState<number | undefined>(undefined);
  const [selectedLineId, setSelectedLineId] = useState<number | undefined>(undefined);
  const [selectedMachineId, setSelectedMachineId] = useState<number | undefined>(undefined);
  const [isExporting, setIsExporting] = useState(false);

  const { fromUtc, toUtc } = useMemo(() => {
    const start = new Date(`${selectedDate}T00:00:00`);
    const end = new Date(`${selectedDate}T23:59:59.999`);
    return {
      fromUtc: Number.isNaN(start.getTime()) ? undefined : start.toISOString(),
      toUtc: Number.isNaN(end.getTime()) ? undefined : end.toISOString(),
    };
  }, [selectedDate]);

  const { data: plants = [] } = useQuery({
    queryKey: ['plants'],
    queryFn: () => plantsApi.getAll(),
    staleTime: 60000,
  });

  const { data: productionLines = [] } = useQuery({
    queryKey: ['production-lines', { plantId: selectedPlantId }],
    queryFn: () => productionLinesApi.getAll(selectedPlantId),
    staleTime: 60000,
  });

  const { data: machines = [] } = useQuery({
    queryKey: ['machines', { plantId: selectedPlantId, productionLineId: selectedLineId }],
    queryFn: () =>
      machinesApi.getAll({
        plantId: selectedPlantId,
        productionLineId: selectedLineId,
      }),
    staleTime: 60000,
  });

  const effectiveLineId = useMemo(() => {
    if (selectedLineId !== undefined) return selectedLineId;
    return productionLines[0]?.id;
  }, [selectedLineId, productionLines]);

  const {
    data: shiftBreakdown = [],
    isLoading: isShiftsLoading,
    isFetching: isShiftsFetching,
    refetch: refetchShifts,
  } = useQuery({
    queryKey: [
      'oee',
      'shifts',
      {
        date: selectedDate,
        plantId: selectedPlantId,
        productionLineId: selectedLineId,
        machineId: selectedMachineId,
      },
    ],
    queryFn: () =>
      oeeApi.getShiftBreakdown({
        date: selectedDate,
        plantId: selectedPlantId,
        productionLineId: selectedLineId,
        machineId: selectedMachineId,
      }),
  });

  const {
    data: lineOee,
    isLoading: isLineOeeLoading,
    isFetching: isLineOeeFetching,
    refetch: refetchLineOee,
  } = useQuery({
    queryKey: ['oee', 'line', effectiveLineId, { fromUtc, toUtc }],
    queryFn: () => oeeApi.getLineOee(effectiveLineId!, { fromUtc, toUtc }),
    enabled: effectiveLineId !== undefined,
  });

  const shiftChartData = useMemo(
    () =>
      shiftBreakdown.map((s) => ({
        name: s.shiftCode,
        shiftName: s.shiftName,
        Availability: Number(s.metrics.availabilityPercent.toFixed(1)),
        Performance: Number(s.metrics.performancePercent.toFixed(1)),
        Quality: Number(s.metrics.qualityPercent.toFixed(1)),
        OEE: Number(s.metrics.oeePercent.toFixed(1)),
      })),
    [shiftBreakdown],
  );

  const lineMachineChartData = useMemo(
    () =>
      (lineOee?.machines ?? []).map((m) => ({
        name: m.machineCode,
        machineName: m.machineName,
        Availability: Number(m.metrics.availabilityPercent.toFixed(1)),
        Performance: Number(m.metrics.performancePercent.toFixed(1)),
        Quality: Number(m.metrics.qualityPercent.toFixed(1)),
        OEE: Number(m.metrics.oeePercent.toFixed(1)),
      })),
    [lineOee],
  );

  const handlePlantChange = (val: string) => {
    setSelectedPlantId(val ? Number(val) : undefined);
    setSelectedLineId(undefined);
    setSelectedMachineId(undefined);
  };

  const handleLineChange = (val: string) => {
    setSelectedLineId(val ? Number(val) : undefined);
    setSelectedMachineId(undefined);
  };

  const handleExportCsv = async () => {
    setIsExporting(true);
    try {
      const savedName = await reportsApi.exportOeeCsv({
        fromUtc,
        toUtc,
        plantId: selectedPlantId,
        productionLineId: selectedLineId,
        fallbackFileName: `oee-report-${selectedDate}.csv`,
      });
      addToast({
        variant: 'success',
        title: 'CSV Raporu İndirildi',
        message: `${savedName} başarıyla dışa aktarıldı.`,
      });
    } catch (err) {
      addToast({
        variant: 'critical',
        title: 'CSV Dışa Aktarma Hatası',
        message: getApiErrorMessage(err),
      });
    } finally {
      setIsExporting(false);
    }
  };

  const hasFilters =
    selectedPlantId !== undefined ||
    selectedLineId !== undefined ||
    selectedMachineId !== undefined;

  const isRefreshing = isShiftsFetching || isLineOeeFetching;

  const handleRefreshAll = () => {
    void refetchShifts();
    if (effectiveLineId !== undefined) {
      void refetchLineOee();
    }
  };

  return (
    <div className="space-y-6">
      {/* Header */}
      <div className="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h1 className="flex items-center gap-2.5 text-xl font-bold tracking-tight text-slate-900">
            <BarChart3 className="h-5 w-5 text-[#047857]" />
            OEE &amp; Üretim Raporları
          </h1>
          <p className="mt-1 text-xs text-slate-500">
            Vardiya bazlı OEE kırılımı, üretim hattı makine karşılaştırması ve Excel uyumlu CSV dışa aktarma.
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2.5">
          <button
            type="button"
            onClick={handleRefreshAll}
            disabled={isRefreshing}
            className="inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8E5] bg-white px-3.5 py-2 text-xs font-semibold text-slate-700 shadow-[0_1px_2px_rgba(15,23,42,0.04)] transition hover:border-[#047857]/40 hover:bg-[#ECFDF5]/60 hover:text-[#065F46] disabled:opacity-60"
          >
            <RefreshCw
              className={`h-3.5 w-3.5 ${isRefreshing ? 'animate-spin text-[#047857]' : 'text-slate-500'}`}
            />
            Yenile
          </button>

          <button
            type="button"
            onClick={() => void handleExportCsv()}
            disabled={isExporting}
            className="inline-flex items-center gap-2 rounded-lg bg-[#047857] px-4 py-2 text-xs font-semibold text-white shadow-xs transition hover:bg-[#065F46] disabled:opacity-60"
          >
            {isExporting ? (
              <Loader2 className="h-4 w-4 animate-spin" />
            ) : (
              <Download className="h-4 w-4" />
            )}
            CSV Dışa Aktar (Excel)
          </button>
        </div>
      </div>

      {/* Filter Bar */}
      <div className="flex flex-wrap items-end gap-3 rounded-xl border border-[#E2E8E5] bg-white p-3.5 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
        <div className="flex min-w-[150px] flex-col gap-1">
          <label htmlFor="report-date" className="text-[11px] font-semibold text-slate-500">
            Tarih
          </label>
          <input
            id="report-date"
            type="date"
            value={selectedDate}
            onChange={(e) => setSelectedDate(e.target.value || getTodayDateString())}
            className="rounded-lg border border-slate-300 bg-white px-2.5 py-1.5 font-mono text-xs text-slate-900 outline-none focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20"
          />
        </div>

        <div className="flex min-w-[170px] flex-1 flex-col gap-1 sm:max-w-[220px]">
          <label htmlFor="report-plant" className="text-[11px] font-semibold text-slate-500">
            Fabrika
          </label>
          <select
            id="report-plant"
            value={selectedPlantId ?? ''}
            onChange={(e) => handlePlantChange(e.target.value)}
            className="rounded-lg border border-slate-300 bg-white px-2.5 py-1.5 text-xs font-medium text-slate-700 outline-none focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20"
          >
            <option value="">Tüm Fabrikalar</option>
            {plants.map((p) => (
              <option key={p.id} value={p.id}>
                {p.code} — {p.name}
              </option>
            ))}
          </select>
        </div>

        <div className="flex min-w-[170px] flex-1 flex-col gap-1 sm:max-w-[220px]">
          <label htmlFor="report-line" className="text-[11px] font-semibold text-slate-500">
            Üretim Hattı
          </label>
          <select
            id="report-line"
            value={selectedLineId ?? ''}
            onChange={(e) => handleLineChange(e.target.value)}
            className="rounded-lg border border-slate-300 bg-white px-2.5 py-1.5 text-xs font-medium text-slate-700 outline-none focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20"
          >
            <option value="">Tüm Hatlar</option>
            {productionLines.map((l) => (
              <option key={l.id} value={l.id}>
                {l.code} — {l.name}
              </option>
            ))}
          </select>
        </div>

        <div className="flex min-w-[170px] flex-1 flex-col gap-1 sm:max-w-[220px]">
          <label htmlFor="report-machine" className="text-[11px] font-semibold text-slate-500">
            Makine (Vardiya Kırılımı)
          </label>
          <select
            id="report-machine"
            value={selectedMachineId ?? ''}
            onChange={(e) =>
              setSelectedMachineId(e.target.value ? Number(e.target.value) : undefined)
            }
            className="rounded-lg border border-slate-300 bg-white px-2.5 py-1.5 text-xs font-medium text-slate-700 outline-none focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20"
          >
            <option value="">Tüm Makineler</option>
            {machines.map((m) => (
              <option key={m.id} value={m.id}>
                {m.code} — {m.name}
              </option>
            ))}
          </select>
        </div>

        {hasFilters && (
          <button
            type="button"
            onClick={() => {
              setSelectedPlantId(undefined);
              setSelectedLineId(undefined);
              setSelectedMachineId(undefined);
            }}
            className="inline-flex items-center gap-1 rounded-lg border border-[#E2E8E5] bg-white px-2.5 py-1.5 text-xs font-semibold text-slate-600 transition hover:border-red-200 hover:bg-red-50 hover:text-red-700"
          >
            <X className="h-3.5 w-3.5" />
            Temizle
          </button>
        )}
      </div>

      {/* Section 1: 3-Shift OEE Breakdown */}
      <section className="rounded-xl border border-[#E2E8E5] bg-white p-5 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
        <div className="mb-4 flex flex-col gap-1 sm:flex-row sm:items-center sm:justify-between">
          <div>
            <h2 className="text-sm font-bold text-slate-900">
              Vardiya Bazlı OEE Kırılımı ({selectedDate})
            </h2>
            <p className="text-xs text-slate-500">
              V1 / V2 / V3 vardiyaları için Kullanılabilirlik, Performans, Kalite ve bileşik OEE yüzdeleri
            </p>
          </div>
          <span className="rounded-md border border-[#A7F3D0] bg-[#ECFDF5] px-2 py-0.5 font-mono text-[11px] font-semibold text-[#065F46]">
            Hedef OEE: %85.0
          </span>
        </div>

        {isShiftsLoading ? (
          <div className="flex h-72 items-center justify-center gap-2 text-xs text-slate-500">
            <Loader2 className="h-5 w-5 animate-spin text-[#047857]" />
            Vardiya OEE verileri hesaplanıyor...
          </div>
        ) : shiftChartData.length === 0 ? (
          <div className="flex h-64 flex-col items-center justify-center rounded-lg border border-dashed border-[#CBD5E1] bg-[#F4F7F5] text-center">
            <Clock className="h-8 w-8 text-slate-400" />
            <p className="mt-2 text-sm font-semibold text-slate-700">
              Seçili tarih için vardiya verisi bulunamadı
            </p>
          </div>
        ) : (
          <>
            <div className="h-72 w-full">
              <ResponsiveContainer width="100%" height="100%">
                <BarChart
                  data={shiftChartData}
                  margin={{ top: 10, right: 16, left: -12, bottom: 0 }}
                >
                  <CartesianGrid strokeDasharray="3 3" stroke="#E2E8E5" />
                  <XAxis
                    dataKey="name"
                    stroke="#CBD5E1"
                    tick={{ fill: '#475569', fontSize: 12 }}
                  />
                  <YAxis
                    domain={[0, 100]}
                    stroke="#CBD5E1"
                    tick={{ fill: '#475569', fontSize: 11 }}
                    tickFormatter={(v: number) => `${v}%`}
                  />
                  <Tooltip
                    cursor={{ fill: 'rgba(4, 120, 87, 0.05)' }}
                    contentStyle={{
                      backgroundColor: '#FFFFFF',
                      borderColor: '#E2E8E5',
                      borderRadius: '0.5rem',
                      fontSize: '12px',
                      color: '#0F172A',
                      boxShadow: '0 4px 12px rgba(15, 23, 42, 0.08)',
                    }}
                    labelStyle={{ color: '#0F172A', fontWeight: 600 }}
                    formatter={(value) => `%${Number(value ?? 0).toFixed(1)}`}
                  />
                  <Legend wrapperStyle={{ fontSize: '12px', paddingTop: '8px', color: '#475569' }} />
                  <ReferenceLine
                    y={85}
                    stroke="#047857"
                    strokeDasharray="4 4"
                    strokeOpacity={0.65}
                  />
                  <Bar
                    dataKey="Availability"
                    name="Kullanılabilirlik %"
                    fill="#0284C7"
                    radius={[4, 4, 0, 0]}
                  />
                  <Bar
                    dataKey="Performance"
                    name="Performans %"
                    fill="#D97706"
                    radius={[4, 4, 0, 0]}
                  />
                  <Bar
                    dataKey="Quality"
                    name="Kalite %"
                    fill="#6366F1"
                    radius={[4, 4, 0, 0]}
                  />
                  <Bar
                    dataKey="OEE"
                    name="OEE %"
                    fill="#047857"
                    radius={[4, 4, 0, 0]}
                  />
                </BarChart>
              </ResponsiveContainer>
            </div>

            {/* 3 White Shift Summary Cards */}
            <div className="mt-5 grid grid-cols-1 gap-3.5 md:grid-cols-3">
              {shiftBreakdown.map((shift) => {
                const m = shift.metrics;
                return (
                  <div
                    key={shift.shiftId}
                    className="rounded-xl border border-[#E2E8E5] bg-[#F8FAF9] p-4"
                  >
                    <div className="flex items-start justify-between gap-2">
                      <div>
                        <div className="flex items-center gap-2">
                          <span className="rounded border border-[#A7F3D0] bg-[#ECFDF5] px-1.5 py-0.5 font-mono text-[11px] font-bold text-[#065F46]">
                            {shift.shiftCode}
                          </span>
                          <span className="text-xs font-bold text-slate-900">
                            {shift.shiftName}
                          </span>
                        </div>
                        <p className="mt-1 font-mono text-[11px] text-slate-500">
                          {formatWindowTime(shift.windowStartUtc)} –{' '}
                          {formatWindowTime(shift.windowEndUtc)}
                        </p>
                      </div>

                      <span
                        className={`rounded-lg border px-2.5 py-1 font-mono text-sm font-bold tabular-nums ${getOeeBadgeClass(m.oeePercent)}`}
                      >
                        %{m.oeePercent.toFixed(1)}
                      </span>
                    </div>

                    <div className="mt-3 grid grid-cols-3 gap-2 border-y border-[#E2E8E5] py-2.5 text-center font-mono text-[11px] tabular-nums">
                      <div>
                        <div className="text-slate-500">A %</div>
                        <div className="font-bold text-sky-700">
                          {m.availabilityPercent.toFixed(1)}
                        </div>
                      </div>
                      <div>
                        <div className="text-slate-500">P %</div>
                        <div className="font-bold text-amber-700">
                          {m.performancePercent.toFixed(1)}
                        </div>
                      </div>
                      <div>
                        <div className="text-slate-500">Q %</div>
                        <div className="font-bold text-indigo-700">
                          {m.qualityPercent.toFixed(1)}
                        </div>
                      </div>
                    </div>

                    <div className="mt-3 flex items-center justify-between text-[11px] text-slate-500">
                      <span>
                        Üretim:{' '}
                        <strong className="font-mono tabular-nums text-slate-900">
                          {m.totalCount.toLocaleString('tr-TR')}
                        </strong>
                      </span>
                      <span>
                        Fire:{' '}
                        <strong
                          className={`font-mono tabular-nums ${m.scrapCount > 0 ? 'text-red-700' : 'text-slate-700'}`}
                        >
                          {m.scrapCount.toLocaleString('tr-TR')}
                        </strong>
                      </span>
                      <span>
                        Duruş:{' '}
                        <strong
                          className={`font-mono tabular-nums ${shift.downtimeEventCount > 0 ? 'text-amber-700' : 'text-slate-700'}`}
                        >
                          {shift.downtimeEventCount}
                        </strong>
                      </span>
                    </div>
                  </div>
                );
              })}
            </div>
          </>
        )}
      </section>

      {/* Section 2: Line / Machine OEE Comparison */}
      <section className="rounded-xl border border-[#E2E8E5] bg-white p-5 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
        <div className="mb-4 flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
          <div>
            <h2 className="flex flex-wrap items-center gap-2 text-sm font-bold text-slate-900">
              <Factory className="h-4 w-4 text-[#047857]" />
              Hat / Makine OEE Karşılaştırması
              {lineOee && (
                <span className="rounded-md border border-[#A7F3D0] bg-[#ECFDF5] px-2 py-0.5 font-mono text-[11px] font-semibold text-[#065F46]">
                  {lineOee.productionLineCode} — {lineOee.productionLineName}
                </span>
              )}
            </h2>
            <p className="mt-0.5 text-xs text-slate-500">
              Seçili üretim hattındaki makinelerin günlük OEE bileşenleri ve detaylı üretim metrikleri.
            </p>
          </div>

          {lineOee && (
            <div className="flex flex-wrap items-center gap-2 font-mono text-xs tabular-nums">
              <span className="rounded-lg border border-[#E2E8E5] bg-[#F8FAF9] px-2.5 py-1 text-slate-600">
                Hat OEE:{' '}
                <strong className={getOeeTextColor(lineOee.aggregatedMetrics.oeePercent)}>
                  %{lineOee.aggregatedMetrics.oeePercent.toFixed(1)}
                </strong>
              </span>
              <span className="rounded-lg border border-[#E2E8E5] bg-[#F8FAF9] px-2.5 py-1 text-slate-600">
                A:{' '}
                <strong className="text-sky-700">
                  %{lineOee.aggregatedMetrics.availabilityPercent.toFixed(1)}
                </strong>
              </span>
              <span className="rounded-lg border border-[#E2E8E5] bg-[#F8FAF9] px-2.5 py-1 text-slate-600">
                P:{' '}
                <strong className="text-amber-700">
                  %{lineOee.aggregatedMetrics.performancePercent.toFixed(1)}
                </strong>
              </span>
              <span className="rounded-lg border border-[#E2E8E5] bg-[#F8FAF9] px-2.5 py-1 text-slate-600">
                Q:{' '}
                <strong className="text-indigo-700">
                  %{lineOee.aggregatedMetrics.qualityPercent.toFixed(1)}
                </strong>
              </span>
            </div>
          )}
        </div>

        {isLineOeeLoading ? (
          <div className="flex h-64 items-center justify-center gap-2 text-xs text-slate-500">
            <Loader2 className="h-5 w-5 animate-spin text-[#047857]" />
            Hat OEE verileri yükleniyor...
          </div>
        ) : !lineOee || lineOee.machines.length === 0 ? (
          <div className="flex h-52 flex-col items-center justify-center rounded-lg border border-dashed border-[#CBD5E1] bg-[#F4F7F5] text-center">
            <Factory className="h-8 w-8 text-slate-400" />
            <p className="mt-2 text-sm font-semibold text-slate-700">
              Karşılaştırılacak hat veya makine OEE verisi bulunamadı
            </p>
          </div>
        ) : (
          <div className="space-y-6">
            {/* Recharts Machine Comparison Chart */}
            <div className="h-72 w-full">
              <ResponsiveContainer width="100%" height="100%">
                <BarChart
                  data={lineMachineChartData}
                  margin={{ top: 10, right: 16, left: -12, bottom: 0 }}
                >
                  <CartesianGrid strokeDasharray="3 3" stroke="#E2E8E5" />
                  <XAxis
                    dataKey="name"
                    stroke="#CBD5E1"
                    tick={{ fill: '#475569', fontSize: 12 }}
                  />
                  <YAxis
                    domain={[0, 100]}
                    stroke="#CBD5E1"
                    tick={{ fill: '#475569', fontSize: 11 }}
                    tickFormatter={(v: number) => `${v}%`}
                  />
                  <Tooltip
                    cursor={{ fill: 'rgba(4, 120, 87, 0.05)' }}
                    contentStyle={{
                      backgroundColor: '#FFFFFF',
                      borderColor: '#E2E8E5',
                      borderRadius: '0.5rem',
                      fontSize: '12px',
                      color: '#0F172A',
                      boxShadow: '0 4px 12px rgba(15, 23, 42, 0.08)',
                    }}
                    labelStyle={{ color: '#0F172A', fontWeight: 600 }}
                    formatter={(value) => `%${Number(value ?? 0).toFixed(1)}`}
                  />
                  <Legend wrapperStyle={{ fontSize: '12px', paddingTop: '8px', color: '#475569' }} />
                  <ReferenceLine
                    y={85}
                    stroke="#047857"
                    strokeDasharray="4 4"
                    strokeOpacity={0.65}
                  />
                  <Bar
                    dataKey="Availability"
                    name="Kullanılabilirlik %"
                    fill="#0284C7"
                    radius={[4, 4, 0, 0]}
                  />
                  <Bar
                    dataKey="Performance"
                    name="Performans %"
                    fill="#D97706"
                    radius={[4, 4, 0, 0]}
                  />
                  <Bar
                    dataKey="Quality"
                    name="Kalite %"
                    fill="#6366F1"
                    radius={[4, 4, 0, 0]}
                  />
                  <Bar
                    dataKey="OEE"
                    name="OEE %"
                    fill="#047857"
                    radius={[4, 4, 0, 0]}
                  />
                </BarChart>
              </ResponsiveContainer>
            </div>

            {/* Detailed Machine OEE Table */}
            <div className="overflow-x-auto rounded-lg border border-[#E2E8E5]">
              <table className="w-full min-w-[920px] text-left text-xs">
                <thead>
                  <tr className="border-b border-[#E2E8E5] bg-[#F8FAF9] text-[11px] font-semibold uppercase tracking-wider text-slate-500">
                    <th className="px-4 py-3">Makine</th>
                    <th className="px-3 py-3 text-right">Planlı Süre</th>
                    <th className="px-3 py-3 text-right">Çalışma Süresi</th>
                    <th className="px-3 py-3 text-right">Plansız Duruş</th>
                    <th className="px-3 py-3 text-right">Sağlam</th>
                    <th className="px-3 py-3 text-right">Fire</th>
                    <th className="px-3 py-3 text-right">A %</th>
                    <th className="px-3 py-3 text-right">P %</th>
                    <th className="px-3 py-3 text-right">Q %</th>
                    <th className="px-4 py-3 text-right">OEE %</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[#E2E8E5]">
                  {lineOee.machines.map((item) => {
                    const m = item.metrics;
                    return (
                      <tr
                        key={item.machineId}
                        className="odd:bg-white even:bg-[#EBF2EE] hover:bg-emerald-50/80 transition-colors"
                      >
                        <td className="px-4 py-3">
                          <Link
                            to={`/machines/${item.machineId}`}
                            className="group inline-flex items-center gap-1.5 text-slate-800 hover:text-[#047857]"
                          >
                            <span className="font-mono text-[11px] font-bold text-[#047857]">
                              {item.machineCode}
                            </span>
                            <span className="font-medium">{item.machineName}</span>
                            <ExternalLink className="h-3 w-3 opacity-0 transition group-hover:opacity-100" />
                          </Link>
                        </td>
                        <td className="px-3 py-3 text-right font-mono tabular-nums text-slate-700">
                          {formatDurationMinutes(m.plannedTimeSeconds)}
                        </td>
                        <td className="px-3 py-3 text-right font-mono tabular-nums font-semibold text-emerald-700">
                          {formatDurationMinutes(m.actualRunTimeSeconds)}
                        </td>
                        <td
                          className={`px-3 py-3 text-right font-mono tabular-nums ${
                            m.unplannedDowntimeSeconds > 0
                              ? 'font-semibold text-red-700'
                              : 'text-slate-400'
                          }`}
                        >
                          {formatDurationMinutes(m.unplannedDowntimeSeconds)}
                        </td>
                        <td className="px-3 py-3 text-right font-mono tabular-nums font-medium text-slate-900">
                          {m.goodCount.toLocaleString('tr-TR')}
                        </td>
                        <td
                          className={`px-3 py-3 text-right font-mono tabular-nums ${
                            m.scrapCount > 0 ? 'font-semibold text-red-700' : 'text-slate-400'
                          }`}
                        >
                          {m.scrapCount.toLocaleString('tr-TR')}
                        </td>
                        <td className="px-3 py-3 text-right font-mono tabular-nums font-semibold text-sky-700">
                          {m.availabilityPercent.toFixed(1)}%
                        </td>
                        <td className="px-3 py-3 text-right font-mono tabular-nums font-semibold text-amber-700">
                          {m.performancePercent.toFixed(1)}%
                        </td>
                        <td className="px-3 py-3 text-right font-mono tabular-nums font-semibold text-indigo-700">
                          {m.qualityPercent.toFixed(1)}%
                        </td>
                        <td className="px-4 py-3 text-right">
                          <span
                            className={`inline-block rounded-md border px-2 py-0.5 font-mono font-bold tabular-nums ${getOeeBadgeClass(m.oeePercent)}`}
                          >
                            {m.oeePercent.toFixed(1)}%
                          </span>
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
          </div>
        )}
      </section>
    </div>
  );
}
