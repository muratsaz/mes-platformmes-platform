import { useMemo, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import {
  Activity,
  AlertOctagon,
  AlertTriangle,
  ArrowUpRight,
  Clock,
  Flame,
  Gauge,
  RefreshCw,
  Search,
  Thermometer,
  Wrench,
} from 'lucide-react';
import {
  Bar,
  BarChart,
  CartesianGrid,
  Cell,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import {
  dashboardApi,
  plantsApi,
  productionLinesApi,
  telemetryApi,
} from '../api/endpoints';
import type { MachineLiveStateDto, MachineStatus } from '../types/mes';

const STATUS_META: Record<
  MachineStatus,
  {
    label: string;
    topBar: string;
    dot: string;
    badge: string;
    cardBorder: string;
  }
> = {
  Running: {
    label: 'Çalışıyor',
    topBar: 'bg-[#059669]',
    dot: 'bg-[#059669]',
    badge: 'border-emerald-200 bg-emerald-50 text-emerald-700',
    cardBorder: 'border-[#E2E8E5] hover:border-[#047857]/35',
  },
  Idle: {
    label: 'Beklemede',
    topBar: 'bg-[#D97706]',
    dot: 'bg-[#D97706]',
    badge: 'border-amber-200 bg-amber-50 text-amber-700',
    cardBorder: 'border-[#E2E8E5] hover:border-amber-400/60',
  },
  Down: {
    label: 'Duruşta',
    topBar: 'bg-[#DC2626]',
    dot: 'bg-[#DC2626] animate-pulse',
    badge: 'border-red-200 bg-red-50 text-red-700',
    cardBorder: 'border-red-200/90 hover:border-red-400',
  },
  Maintenance: {
    label: 'Bakımda',
    topBar: 'bg-[#0284C7]',
    dot: 'bg-[#0284C7]',
    badge: 'border-sky-200 bg-sky-50 text-sky-700',
    cardBorder: 'border-[#E2E8E5] hover:border-sky-400/60',
  },
};

const PARETO_COLORS = [
  '#047857',
  '#059669',
  '#10B981',
  '#34D399',
  '#0284C7',
  '#64748B',
];

function getOeeTextColor(oee: number): string {
  if (oee >= 80) return 'text-emerald-700';
  if (oee >= 60) return 'text-amber-700';
  return 'text-red-700';
}

function getOeeBarColor(oee: number): string {
  if (oee >= 80) return 'bg-[#059669]';
  if (oee >= 60) return 'bg-[#D97706]';
  return 'bg-[#DC2626]';
}

function formatDurationMinutes(seconds: number): string {
  const mins = Math.round(seconds / 60);
  if (mins < 60) return `${mins} dk`;
  const hrs = Math.floor(mins / 60);
  const rem = mins % 60;
  return `${hrs}s ${rem}dk`;
}

export function DashboardPage() {
  const navigate = useNavigate();

  const [selectedPlantId, setSelectedPlantId] = useState<number | undefined>(undefined);
  const [selectedLineId, setSelectedLineId] = useState<number | undefined>(undefined);
  const [statusFilter, setStatusFilter] = useState<MachineStatus | 'ALL'>('ALL');
  const [searchTerm, setSearchTerm] = useState('');

  const {
    data: summary,
    isLoading: summaryLoading,
    refetch: refetchSummary,
  } = useQuery({
    queryKey: ['dashboard', 'summary'],
    queryFn: dashboardApi.getSummary,
    refetchInterval: 15000,
  });

  const {
    data: liveMachines = [],
    isLoading: liveLoading,
    isFetching: liveFetching,
    refetch: refetchLive,
  } = useQuery({
    queryKey: ['telemetry', 'live'],
    queryFn: () => telemetryApi.getLive(),
    refetchInterval: 30000,
  });

  const { data: plants = [] } = useQuery({
    queryKey: ['plants'],
    queryFn: plantsApi.getAll,
    staleTime: 60000,
  });

  const { data: lines = [] } = useQuery({
    queryKey: ['production-lines', selectedPlantId ?? 'all'],
    queryFn: () => productionLinesApi.getAll(selectedPlantId),
    staleTime: 60000,
  });

  const filteredMachines = useMemo(() => {
    const q = searchTerm.trim().toLowerCase();
    return liveMachines.filter((m) => {
      if (selectedPlantId && m.plantId !== selectedPlantId) return false;
      if (selectedLineId && m.productionLineId !== selectedLineId) return false;
      if (statusFilter !== 'ALL' && m.status !== statusFilter) return false;
      if (q) {
        const hay = `${m.machineCode} ${m.machineName} ${m.productionLineName} ${m.plantName} ${m.activeWorkOrderNumber ?? ''} ${m.productName ?? ''}`.toLowerCase();
        if (!hay.includes(q)) return false;
      }
      return true;
    });
  }, [liveMachines, selectedPlantId, selectedLineId, statusFilter, searchTerm]);

  const paretoData = useMemo(
    () =>
      (summary?.topDowntimeReasons ?? []).map((item) => ({
        name: item.reasonName,
        minutes: Number((item.totalDurationSeconds / 60).toFixed(1)),
        eventCount: item.eventCount,
        percentage: item.percentage,
        totalDurationSeconds: item.totalDurationSeconds,
      })),
    [summary],
  );

  const handlePlantChange = (val: string) => {
    const parsed = val ? Number(val) : undefined;
    setSelectedPlantId(parsed);
    setSelectedLineId(undefined);
  };

  const handleManualRefresh = () => {
    void refetchSummary();
    void refetchLive();
  };

  return (
    <div className="space-y-6">
      {/* Page Title & Actions */}
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-xl font-bold tracking-tight text-slate-900">
            Canlı Fabrika İzleme Paneli
          </h1>
          <p className="mt-0.5 text-xs text-slate-500">
            Anlık makine telemetrisi, OEE performansı ve son 24 saat duruş analizi
          </p>
        </div>
        <button
          type="button"
          onClick={handleManualRefresh}
          className="inline-flex items-center gap-2 rounded-lg border border-[#E2E8E5] bg-white px-3.5 py-2 text-xs font-semibold text-slate-700 shadow-[0_1px_2px_rgba(15,23,42,0.04)] transition hover:border-[#047857]/40 hover:bg-[#ECFDF5]/60 hover:text-[#065F46]"
        >
          <RefreshCw
            className={`h-3.5 w-3.5 ${liveFetching ? 'animate-spin text-[#047857]' : 'text-slate-500'}`}
          />
          <span>Yenile</span>
        </button>
      </div>

      {/* Top KPI Strip */}
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
        {/* Card 1: Machine Status Breakdown */}
        <div className="relative overflow-hidden rounded-xl border border-[#E2E8E5] bg-white p-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
          <div className="absolute top-0 right-0 left-0 h-1 bg-[#047857]" />
          <div className="flex items-center justify-between">
            <span className="text-xs font-semibold uppercase tracking-wider text-slate-500">
              Makine Durumları
            </span>
            <div className="flex h-7 w-7 items-center justify-center rounded-lg border border-emerald-200 bg-[#ECFDF5] text-[#047857]">
              <Activity className="h-4 w-4" />
            </div>
          </div>
          <div className="mt-2.5 flex items-baseline gap-2">
            <span className="font-mono tabular-nums text-3xl font-bold text-slate-900">
              {summaryLoading ? '—' : (summary?.machineCounts.running ?? 0)}
            </span>
            <span className="font-mono tabular-nums text-xs text-slate-500">
              / {summary?.machineCounts.total ?? 0} çalışıyor
            </span>
          </div>
          <div className="mt-3 grid grid-cols-4 gap-1.5 text-center text-[11px]">
            <div className="rounded-md border border-emerald-200 bg-emerald-50 py-1">
              <div className="font-mono tabular-nums font-bold text-emerald-700">
                {summary?.machineCounts.running ?? 0}
              </div>
              <div className="text-[10px] font-medium text-emerald-700/80">Aktif</div>
            </div>
            <div className="rounded-md border border-amber-200 bg-amber-50 py-1">
              <div className="font-mono tabular-nums font-bold text-amber-700">
                {summary?.machineCounts.idle ?? 0}
              </div>
              <div className="text-[10px] font-medium text-amber-700/80">Bekleme</div>
            </div>
            <div className="rounded-md border border-red-200 bg-red-50 py-1">
              <div className="font-mono tabular-nums font-bold text-red-700">
                {summary?.machineCounts.down ?? 0}
              </div>
              <div className="text-[10px] font-medium text-red-700/80">Duruş</div>
            </div>
            <div className="rounded-md border border-sky-200 bg-sky-50 py-1">
              <div className="font-mono tabular-nums font-bold text-sky-700">
                {summary?.machineCounts.maintenance ?? 0}
              </div>
              <div className="text-[10px] font-medium text-sky-700/80">Bakım</div>
            </div>
          </div>
        </div>

        {/* Card 2: Average OEE with A/P/Q mini-bars */}
        <div className="relative overflow-hidden rounded-xl border border-[#E2E8E5] bg-white p-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
          <div className="absolute top-0 right-0 left-0 h-1 bg-[#059669]" />
          <div className="flex items-center justify-between">
            <span className="text-xs font-semibold uppercase tracking-wider text-slate-500">
              Ortalama OEE
            </span>
            <div className="flex h-7 w-7 items-center justify-center rounded-lg border border-emerald-200 bg-[#ECFDF5] text-emerald-700">
              <Gauge className="h-4 w-4" />
            </div>
          </div>
          <div className="mt-2 flex items-baseline gap-2">
            <span
              className={`font-mono tabular-nums text-3xl font-bold ${getOeeTextColor(
                summary?.averageOeePercent ?? 0,
              )}`}
            >
              {summaryLoading
                ? '—'
                : `${(summary?.averageOeePercent ?? 0).toFixed(1)}%`}
            </span>
            <span className="text-xs text-slate-500">Son 24 saat</span>
          </div>
          <div className="mt-3 space-y-1.5">
            <OeeMiniBar
              label="Erişilebilirlik (A)"
              value={summary?.averageAvailabilityPercent ?? 0}
              barColor="bg-[#0284C7]"
            />
            <OeeMiniBar
              label="Performans (P)"
              value={summary?.averagePerformancePercent ?? 0}
              barColor="bg-[#D97706]"
            />
            <OeeMiniBar
              label="Kalite (Q)"
              value={summary?.averageQualityPercent ?? 0}
              barColor="bg-[#059669]"
            />
          </div>
        </div>

        {/* Card 3: Active & Critical Alerts */}
        <Link
          to="/alerts"
          className="group relative overflow-hidden rounded-xl border border-[#E2E8E5] bg-white p-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)] transition hover:border-red-300 hover:shadow-[0_4px_12px_rgba(15,23,42,0.06)]"
        >
          <div
            className={`absolute top-0 right-0 left-0 h-1 ${
              (summary?.criticalAlertsCount ?? 0) > 0
                ? 'bg-[#DC2626]'
                : 'bg-[#D97706]'
            }`}
          />
          <div className="flex items-center justify-between">
            <span className="text-xs font-semibold uppercase tracking-wider text-slate-500">
              Aktif Alarmlar
            </span>
            <div
              className={`flex h-7 w-7 items-center justify-center rounded-lg border ${
                (summary?.criticalAlertsCount ?? 0) > 0
                  ? 'border-red-200 bg-red-50 text-red-700'
                  : 'border-amber-200 bg-amber-50 text-amber-700'
              }`}
            >
              <AlertOctagon
                className={`h-4 w-4 ${
                  (summary?.criticalAlertsCount ?? 0) > 0 ? 'animate-pulse' : ''
                }`}
              />
            </div>
          </div>
          <div className="mt-2.5 flex items-baseline gap-3">
            <span className="font-mono tabular-nums text-3xl font-bold text-slate-900">
              {summaryLoading ? '—' : (summary?.activeAlertsCount ?? 0)}
            </span>
            {(summary?.criticalAlertsCount ?? 0) > 0 && (
              <span className="inline-flex items-center gap-1.5 rounded-full border border-red-200 bg-red-50 px-2 py-0.5 font-mono tabular-nums text-xs font-semibold text-red-700">
                <span className="h-1.5 w-1.5 rounded-full bg-[#DC2626] animate-ping" />
                {summary?.criticalAlertsCount} Kritik
              </span>
            )}
          </div>
          <div className="mt-4 flex items-center justify-between text-xs font-medium text-slate-500">
            <span className="group-hover:text-slate-900">Alarm Merkezine Git</span>
            <ArrowUpRight className="h-3.5 w-3.5 text-slate-400 transition group-hover:translate-x-0.5 group-hover:-translate-y-0.5 group-hover:text-red-700" />
          </div>
        </Link>

        {/* Card 4: Open Downtimes */}
        <Link
          to="/downtimes"
          className="group relative overflow-hidden rounded-xl border border-[#E2E8E5] bg-white p-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)] transition hover:border-amber-300 hover:shadow-[0_4px_12px_rgba(15,23,42,0.06)]"
        >
          <div
            className={`absolute top-0 right-0 left-0 h-1 ${
              (summary?.openDowntimesCount ?? 0) > 0
                ? 'bg-[#D97706]'
                : 'bg-[#059669]'
            }`}
          />
          <div className="flex items-center justify-between">
            <span className="text-xs font-semibold uppercase tracking-wider text-slate-500">
              Açık Duruşlar
            </span>
            <div className="flex h-7 w-7 items-center justify-center rounded-lg border border-amber-200 bg-amber-50 text-amber-700">
              <Clock className="h-4 w-4" />
            </div>
          </div>
          <div className="mt-2.5 flex items-baseline gap-2">
            <span
              className={`font-mono tabular-nums text-3xl font-bold ${
                (summary?.openDowntimesCount ?? 0) > 0
                  ? 'text-amber-700'
                  : 'text-emerald-700'
              }`}
            >
              {summaryLoading ? '—' : (summary?.openDowntimesCount ?? 0)}
            </span>
            <span className="text-xs text-slate-500">devam eden duruş</span>
          </div>
          <div className="mt-4 flex items-center justify-between text-xs font-medium text-slate-500">
            <span className="group-hover:text-slate-900">Duruş Yönetimine Git</span>
            <ArrowUpRight className="h-3.5 w-3.5 text-slate-400 transition group-hover:translate-x-0.5 group-hover:-translate-y-0.5 group-hover:text-amber-700" />
          </div>
        </Link>
      </div>

      {/* Filter Toolbar */}
      <div className="flex flex-col gap-3 rounded-xl border border-[#E2E8E5] bg-white p-3.5 shadow-[0_1px_2px_rgba(15,23,42,0.04)] lg:flex-row lg:items-center lg:justify-between">
        <div className="flex flex-wrap items-center gap-2.5">
          {/* Plant Select */}
          <select
            value={selectedPlantId ?? ''}
            onChange={(e) => handlePlantChange(e.target.value)}
            aria-label="Fabrika Filtresi"
            className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-xs font-medium text-slate-700 transition focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20 focus:outline-none"
          >
            <option value="">Tüm Fabrikalar</option>
            {plants.map((plant) => (
              <option key={plant.id} value={plant.id}>
                {plant.name}
              </option>
            ))}
          </select>

          {/* Line Select */}
          <select
            value={selectedLineId ?? ''}
            onChange={(e) =>
              setSelectedLineId(e.target.value ? Number(e.target.value) : undefined)
            }
            aria-label="Üretim Hattı Filtresi"
            className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-xs font-medium text-slate-700 transition focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20 focus:outline-none"
          >
            <option value="">Tüm Üretim Hatları</option>
            {lines.map((line) => (
              <option key={line.id} value={line.id}>
                {line.name}
              </option>
            ))}
          </select>

          {/* Status Filter Pills */}
          <div className="flex flex-wrap items-center gap-1 rounded-lg border border-[#E2E8E5] bg-[#F4F7F5] p-1">
            {(
              [
                { key: 'ALL', label: 'Tümü' },
                { key: 'Running', label: 'Çalışıyor' },
                { key: 'Idle', label: 'Bekleme' },
                { key: 'Down', label: 'Duruşta' },
                { key: 'Maintenance', label: 'Bakım' },
              ] as const
            ).map((pill) => (
              <button
                key={pill.key}
                type="button"
                onClick={() => setStatusFilter(pill.key)}
                className={`rounded-md px-2.5 py-1 text-xs font-semibold transition ${
                  statusFilter === pill.key
                    ? 'bg-[#047857] text-white shadow-xs'
                    : 'text-slate-600 hover:bg-white hover:text-slate-900'
                }`}
              >
                {pill.label}
              </button>
            ))}
          </div>
        </div>

        {/* Search */}
        <div className="relative w-full lg:w-64">
          <Search className="pointer-events-none absolute top-1/2 left-2.5 h-3.5 w-3.5 -translate-y-1/2 text-slate-400" />
          <input
            type="text"
            value={searchTerm}
            onChange={(e) => setSearchTerm(e.target.value)}
            placeholder="Makine kodu, hat veya iş emri..."
            className="w-full rounded-lg border border-slate-300 bg-white py-1.5 pr-3 pl-8 text-xs text-slate-900 placeholder-slate-400 transition focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20 focus:outline-none"
          />
        </div>
      </div>

      {/* Live Machines Grid */}
      <div>
        <div className="mb-3 flex items-center justify-between">
          <h2 className="text-xs font-bold uppercase tracking-wider text-slate-600">
            Canlı Makine Durumları{' '}
            <span className="font-mono tabular-nums text-[#047857]">
              ({filteredMachines.length})
            </span>
          </h2>
          <span className="text-[11px] text-slate-500">
            Detay ve canlı grafikler için makine kartına tıklayın
          </span>
        </div>

        {liveLoading ? (
          <div className="grid grid-cols-1 gap-4 md:grid-cols-2 xl:grid-cols-3">
            {Array.from({ length: 6 }).map((_, idx) => (
              <div
                key={idx}
                className="h-56 animate-pulse rounded-xl border border-[#E2E8E5] bg-white"
              />
            ))}
          </div>
        ) : filteredMachines.length === 0 ? (
          <div className="rounded-xl border border-[#E2E8E5] bg-white p-10 text-center text-sm text-slate-500 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
            Seçilen filtrelere uygun makine bulunamadı.
          </div>
        ) : (
          <div className="grid grid-cols-1 gap-4 md:grid-cols-2 xl:grid-cols-3">
            {filteredMachines.map((machine) => (
              <MachineLiveCard
                key={machine.machineId}
                machine={machine}
                onSelect={() => navigate(`/machines/${machine.machineId}`)}
              />
            ))}
          </div>
        )}
      </div>

      {/* Last 24h Downtime Pareto Chart */}
      <div className="rounded-xl border border-[#E2E8E5] bg-white p-5 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
        <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
          <div>
            <h2 className="text-xs font-bold uppercase tracking-wider text-slate-800">
              Son 24 Saat Duruş Nedenleri (Pareto)
            </h2>
            <p className="mt-0.5 text-xs text-slate-500">
              Toplam duruş süresine göre en yüksek etkiye sahip duruş nedenleri (dakika)
            </p>
          </div>
          <Link
            to="/downtimes"
            className="text-xs font-semibold text-[#047857] transition hover:text-[#065F46]"
          >
            Tüm Duruşlar &rarr;
          </Link>
        </div>

        {paretoData.length === 0 ? (
          <div className="flex h-52 items-center justify-center rounded-lg border border-dashed border-[#CBD5E1] bg-[#F4F7F5] text-xs text-slate-500">
            Son 24 saatte kayıtlı duruş verisi bulunmuyor.
          </div>
        ) : (
          <div className="h-64 w-full">
            <ResponsiveContainer width="100%" height="100%">
              <BarChart
                data={paretoData}
                layout="vertical"
                margin={{ top: 4, right: 28, left: 12, bottom: 4 }}
              >
                <CartesianGrid
                  strokeDasharray="3 3"
                  stroke="#E2E8E5"
                  horizontal={false}
                />
                <XAxis
                  type="number"
                  stroke="#CBD5E1"
                  tick={{ fill: '#475569', fontSize: 11 }}
                  tickFormatter={(v: number) => `${v} dk`}
                />
                <YAxis
                  type="category"
                  dataKey="name"
                  stroke="#CBD5E1"
                  tick={{ fill: '#475569', fontSize: 11 }}
                  width={150}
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
                  labelStyle={{
                    color: '#0F172A',
                    fontWeight: 600,
                    marginBottom: '2px',
                  }}
                  formatter={(
                    value: unknown,
                    _name: unknown,
                    props: {
                      payload?: {
                        eventCount: number;
                        percentage: number;
                        totalDurationSeconds: number;
                      };
                    },
                  ) => {
                    const p = props.payload;
                    if (!p) return [`${String(value)} dk`, 'Süre'];
                    return [
                      `${formatDurationMinutes(p.totalDurationSeconds)} (${p.eventCount} olay · %${p.percentage.toFixed(1)})`,
                      'Toplam Duruş',
                    ];
                  }}
                />
                <Bar dataKey="minutes" radius={[0, 4, 4, 0]} barSize={22}>
                  {paretoData.map((entry, idx) => (
                    <Cell
                      key={entry.name}
                      fill={PARETO_COLORS[idx % PARETO_COLORS.length]}
                    />
                  ))}
                </Bar>
              </BarChart>
            </ResponsiveContainer>
          </div>
        )}
      </div>
    </div>
  );
}

function OeeMiniBar({
  label,
  value,
  barColor,
}: {
  label: string;
  value: number;
  barColor: string;
}) {
  const clamped = Math.max(0, Math.min(100, value));
  return (
    <div className="space-y-0.5">
      <div className="flex items-center justify-between text-[11px]">
        <span className="text-slate-600">{label}</span>
        <span className="font-mono tabular-nums font-semibold text-slate-900">
          {value.toFixed(1)}%
        </span>
      </div>
      <div className="h-1.5 w-full overflow-hidden rounded-full bg-slate-100">
        <div
          className={`h-full rounded-full transition-all duration-500 ${barColor}`}
          style={{ width: `${clamped}%` }}
        />
      </div>
    </div>
  );
}

function MachineLiveCard({
  machine,
  onSelect,
}: {
  machine: MachineLiveStateDto;
  onSelect: () => void;
}) {
  const meta = STATUS_META[machine.status] ?? STATUS_META.Idle;

  const isLowSpeed =
    machine.status === 'Running' && machine.speed < machine.minSpeedThreshold;
  const isHighTemp = machine.temperature > machine.maxTemperatureThreshold;

  const hasWorkOrder = Boolean(machine.activeWorkOrderNumber);
  const progress = Math.max(0, Math.min(100, machine.completionPercentage ?? 0));
  const oeeClamped = Math.max(0, Math.min(100, machine.currentOeePercent));

  return (
    <button
      type="button"
      onClick={onSelect}
      className={`group flex w-full flex-col justify-between overflow-hidden rounded-xl border bg-white text-left shadow-[0_1px_2px_rgba(15,23,42,0.04)] transition hover:shadow-[0_4px_12px_rgba(15,23,42,0.06)] ${meta.cardBorder}`}
    >
      {/* Crisp colored top status accent bar */}
      <div className={`h-1 w-full ${meta.topBar}`} />

      <div className="flex flex-1 flex-col justify-between p-4">
        {/* Header */}
        <div>
          <div className="flex items-start justify-between gap-2">
            <div className="min-w-0">
              <div className="flex items-center gap-2">
                <span className={`h-2 w-2 shrink-0 rounded-full ${meta.dot}`} />
                <span className="font-mono text-sm font-bold tracking-tight text-slate-900">
                  {machine.machineCode}
                </span>
                <span
                  className={`rounded-md border px-2 py-0.5 text-[10px] font-semibold ${meta.badge}`}
                >
                  {meta.label}
                </span>
              </div>
              <p className="mt-1 truncate text-xs font-semibold text-slate-700">
                {machine.machineName}
              </p>
              <p className="truncate text-[11px] text-slate-500">
                {machine.plantName} · {machine.productionLineName}
              </p>
            </div>

            <div className="shrink-0 text-right">
              <div className="text-[10px] font-semibold uppercase tracking-wider text-slate-500">
                OEE
              </div>
              <div
                className={`font-mono tabular-nums text-lg font-bold leading-tight ${getOeeTextColor(
                  machine.currentOeePercent,
                )}`}
              >
                {machine.currentOeePercent.toFixed(1)}%
              </div>
            </div>
          </div>

          {/* Crisp OEE progress bar */}
          <div className="mt-2.5 h-1.5 w-full overflow-hidden rounded-full bg-slate-100">
            <div
              className={`h-full rounded-full transition-all duration-500 ${getOeeBarColor(
                machine.currentOeePercent,
              )}`}
              style={{ width: `${oeeClamped}%` }}
            />
          </div>

          {/* Live Telemetry Metrics */}
          <div className="mt-3.5 grid grid-cols-2 gap-2.5">
            <div
              className={`rounded-lg border p-2.5 ${
                isLowSpeed
                  ? 'border-amber-300 bg-amber-50'
                  : 'border-[#E2E8E5] bg-[#F8FAF9]'
              }`}
            >
              <div className="flex items-center justify-between text-[11px] font-medium text-slate-500">
                <span className="flex items-center gap-1">
                  <Gauge
                    className={`h-3.5 w-3.5 ${
                      isLowSpeed ? 'text-amber-700' : 'text-[#047857]'
                    }`}
                  />
                  Hız
                </span>
                {isLowSpeed && (
                  <AlertTriangle className="h-3.5 w-3.5 text-amber-600" />
                )}
              </div>
              <div
                className={`font-mono tabular-nums mt-1 text-base font-bold ${
                  isLowSpeed ? 'text-amber-800' : 'text-slate-900'
                }`}
              >
                {machine.speed.toFixed(1)}
                <span className="ml-1 text-[10px] font-normal text-slate-500">
                  / min {machine.minSpeedThreshold}
                </span>
              </div>
            </div>

            <div
              className={`rounded-lg border p-2.5 ${
                isHighTemp
                  ? 'border-red-300 bg-red-50'
                  : 'border-[#E2E8E5] bg-[#F8FAF9]'
              }`}
            >
              <div className="flex items-center justify-between text-[11px] font-medium text-slate-500">
                <span className="flex items-center gap-1">
                  <Thermometer
                    className={`h-3.5 w-3.5 ${
                      isHighTemp ? 'text-red-700' : 'text-slate-500'
                    }`}
                  />
                  Sıcaklık
                </span>
                {isHighTemp && (
                  <Flame className="h-3.5 w-3.5 text-red-600 animate-pulse" />
                )}
              </div>
              <div
                className={`font-mono tabular-nums mt-1 text-base font-bold ${
                  isHighTemp ? 'text-red-700' : 'text-slate-900'
                }`}
              >
                {machine.temperature.toFixed(1)}°C
                <span className="ml-1 text-[10px] font-normal text-slate-500">
                  / max {machine.maxTemperatureThreshold}°
                </span>
              </div>
            </div>
          </div>
        </div>

        {/* Active Work Order */}
        <div className="mt-3.5 border-t border-[#E2E8E5] pt-3">
          {hasWorkOrder ? (
            <div>
              <div className="flex items-center justify-between text-[11px]">
                <span className="rounded border border-[#A7F3D0] bg-[#ECFDF5] px-1.5 py-0.5 font-mono font-semibold text-[#065F46]">
                  {machine.activeWorkOrderNumber}
                </span>
                <span className="font-mono tabular-nums font-semibold text-slate-700">
                  {machine.producedQuantity ?? 0} / {machine.targetQuantity ?? 0}
                </span>
              </div>
              <p className="mt-1 truncate text-[11px] font-medium text-slate-600">
                {machine.productName}
              </p>
              <div className="mt-1.5 flex items-center gap-2">
                <div className="h-1.5 flex-1 overflow-hidden rounded-full bg-slate-100">
                  <div
                    className="h-full rounded-full bg-[#047857] transition-all duration-500"
                    style={{ width: `${progress}%` }}
                  />
                </div>
                <span className="font-mono tabular-nums text-[10px] font-semibold text-slate-600">
                  %{progress.toFixed(0)}
                </span>
              </div>
            </div>
          ) : (
            <div className="flex items-center justify-between text-[11px] text-slate-500">
              <span className="flex items-center gap-1.5">
                <Wrench className="h-3.5 w-3.5 text-slate-400" />
                Aktif iş emri atanmamış
              </span>
              <span className="font-mono tabular-nums text-[10px] text-slate-500">
                {new Date(machine.lastUpdatedUtc).toLocaleTimeString('tr-TR')}
              </span>
            </div>
          )}
        </div>
      </div>
    </button>
  );
}
