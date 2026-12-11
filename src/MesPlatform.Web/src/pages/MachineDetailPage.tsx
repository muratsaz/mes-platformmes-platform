import { useEffect, useMemo, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertOctagon,
  AlertTriangle,
  ArrowLeft,
  Bell,
  Check,
  CheckCheck,
  ChevronRight,
  Clock,
  ClipboardList,
  Cpu,
  Flame,
  Gauge,
  Info,
  Loader2,
  RefreshCw,
  Tag,
  Thermometer,
  Wrench,
} from 'lucide-react';
import {
  Area,
  AreaChart,
  CartesianGrid,
  ReferenceLine,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import {
  alertsApi,
  downtimesApi,
  machinesApi,
  oeeApi,
  telemetryApi,
} from '../api/endpoints';
import { useSignalR } from '../realtime/SignalRContext';
import { useToast } from '../components/ToastContext';
import { AssignDowntimeReasonModal } from '../components/AssignDowntimeReasonModal';
import type {
  AlertSeverity,
  AlertStatus,
  DowntimeEventDto,
  MachineStatus,
} from '../types/mes';

const STATUS_META: Record<
  MachineStatus,
  {
    label: string;
    dot: string;
    badge: string;
    activeBtn: string;
  }
> = {
  Running: {
    label: 'Çalışıyor',
    dot: 'bg-[#059669]',
    badge: 'border-emerald-200 bg-emerald-50 text-emerald-700',
    activeBtn: 'border-emerald-300 bg-emerald-50 text-emerald-800 shadow-2xs',
  },
  Idle: {
    label: 'Beklemede',
    dot: 'bg-[#D97706]',
    badge: 'border-amber-200 bg-amber-50 text-amber-700',
    activeBtn: 'border-amber-300 bg-amber-50 text-amber-800 shadow-2xs',
  },
  Down: {
    label: 'Duruşta',
    dot: 'bg-[#DC2626] animate-pulse',
    badge: 'border-red-200 bg-red-50 text-red-700',
    activeBtn: 'border-red-300 bg-red-50 text-red-800 shadow-2xs',
  },
  Maintenance: {
    label: 'Bakımda',
    dot: 'bg-[#0284C7]',
    badge: 'border-sky-200 bg-sky-50 text-sky-700',
    activeBtn: 'border-sky-300 bg-sky-50 text-sky-800 shadow-2xs',
  },
};

const ALL_STATUSES: MachineStatus[] = ['Running', 'Idle', 'Down', 'Maintenance'];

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

function formatDurationHms(totalSeconds: number): string {
  const safe = Math.max(0, Math.floor(totalSeconds));
  const hrs = Math.floor(safe / 3600);
  const mins = Math.floor((safe % 3600) / 60);
  const secs = safe % 60;
  const pad = (n: number) => String(n).padStart(2, '0');
  if (hrs > 0) return `${pad(hrs)}:${pad(mins)}:${pad(secs)}`;
  return `${pad(mins)}:${pad(secs)}`;
}

function formatMinutesShort(seconds: number): string {
  const mins = Math.round(seconds / 60);
  if (mins < 60) return `${mins} dk`;
  const hrs = Math.floor(mins / 60);
  const rem = mins % 60;
  return `${hrs}s ${rem}dk`;
}

function SeverityBadge({ severity }: { severity: AlertSeverity }) {
  if (severity === 'Critical') {
    return (
      <span className="inline-flex items-center gap-1 rounded-md border border-red-200 bg-red-50 px-2 py-0.5 text-[11px] font-semibold text-red-700">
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

function AlertStatusBadge({ status }: { status: AlertStatus }) {
  if (status === 'Active') {
    return (
      <span className="rounded-md border border-red-200 bg-red-50 px-2 py-0.5 text-[10px] font-semibold text-red-700">
        Aktif
      </span>
    );
  }
  if (status === 'Acknowledged') {
    return (
      <span className="rounded-md border border-amber-200 bg-amber-50 px-2 py-0.5 text-[10px] font-semibold text-amber-700">
        Onaylandı
      </span>
    );
  }
  return (
    <span className="rounded-md border border-emerald-200 bg-emerald-50 px-2 py-0.5 text-[10px] font-semibold text-emerald-700">
      Çözüldü
    </span>
  );
}

export function MachineDetailPage() {
  const { id } = useParams<{ id: string }>();
  const machineId = Number(id);
  const isValidId = Number.isInteger(machineId) && machineId > 0;

  const queryClient = useQueryClient();
  const { connectionState, joinMachineGroup, leaveMachineGroup } = useSignalR();
  const { addToast } = useToast();

  const [assigningDowntime, setAssigningDowntime] = useState<DowntimeEventDto | null>(null);
  const [nowTick, setNowTick] = useState(() => Date.now());
  const [busyAlertId, setBusyAlertId] = useState<number | null>(null);

  useEffect(() => {
    if (!isValidId) return;
    if (connectionState === 'Connected') {
      void joinMachineGroup(machineId);
    }
    return () => {
      void leaveMachineGroup(machineId);
    };
  }, [isValidId, machineId, connectionState, joinMachineGroup, leaveMachineGroup]);

  useEffect(() => {
    const timer = window.setInterval(() => setNowTick(Date.now()), 1000);
    return () => window.clearInterval(timer);
  }, []);

  const {
    data: machine,
    isLoading: machineLoading,
    isError: machineError,
    refetch: refetchMachine,
  } = useQuery({
    queryKey: ['machine', machineId],
    queryFn: () => machinesApi.getById(machineId),
    enabled: isValidId,
  });

  const { data: liveMachines = [] } = useQuery({
    queryKey: ['telemetry', 'live'],
    queryFn: () => telemetryApi.getLive(),
    enabled: isValidId,
    refetchInterval: 30000,
  });

  const liveState = useMemo(
    () => liveMachines.find((m) => m.machineId === machineId) ?? null,
    [liveMachines, machineId],
  );

  const { data: oeeReport, refetch: refetchOee } = useQuery({
    queryKey: ['oee', 'machine', machineId],
    queryFn: () => oeeApi.getMachineOee(machineId),
    enabled: isValidId,
    refetchInterval: 20000,
  });

  const {
    data: telemetryHistory = [],
    isLoading: historyLoading,
    refetch: refetchHistory,
  } = useQuery({
    queryKey: ['telemetry', 'history', machineId, 60],
    queryFn: () => telemetryApi.getMachineHistory(machineId, { limit: 60 }),
    enabled: isValidId,
  });

  const {
    data: downtimes = [],
    isLoading: downtimesLoading,
    refetch: refetchDowntimes,
  } = useQuery({
    queryKey: ['downtimes', 'machine', machineId],
    queryFn: () => downtimesApi.getAll({ machineId }),
    enabled: isValidId,
  });

  const {
    data: alerts = [],
    isLoading: alertsLoading,
    refetch: refetchAlerts,
  } = useQuery({
    queryKey: ['alerts', 'machine', machineId],
    queryFn: () => alertsApi.getAll({ machineId }),
    enabled: isValidId,
  });

  const statusMutation = useMutation({
    mutationFn: (newStatus: MachineStatus) => machinesApi.updateStatus(machineId, newStatus),
    onSuccess: (updated) => {
      void queryClient.invalidateQueries({ queryKey: ['machine', machineId] });
      void queryClient.invalidateQueries({ queryKey: ['telemetry', 'live'] });
      void queryClient.invalidateQueries({ queryKey: ['dashboard', 'summary'] });
      addToast({
        variant: 'success',
        title: 'Makine Durumu Güncellendi',
        message: `${updated.code} durumu "${STATUS_META[updated.status].label}" olarak değiştirildi.`,
      });
    },
    onError: () => {
      addToast({
        variant: 'critical',
        title: 'Durum Değiştirilemedi',
        message: 'Makine durumu güncellenirken bir hata oluştu.',
      });
    },
  });

  const acknowledgeMutation = useMutation({
    mutationFn: (alertId: number) => alertsApi.acknowledge(alertId),
    onMutate: (alertId) => setBusyAlertId(alertId),
    onSuccess: (updated) => {
      void queryClient.invalidateQueries({ queryKey: ['alerts'] });
      void queryClient.invalidateQueries({ queryKey: ['dashboard', 'summary'] });
      addToast({
        variant: 'info',
        title: 'Alarm Onaylandı',
        message: `${updated.title} onaylandı.`,
      });
    },
    onError: () => {
      addToast({
        variant: 'critical',
        title: 'İşlem Başarısız',
        message: 'Alarm onaylanamadı.',
      });
    },
    onSettled: () => setBusyAlertId(null),
  });

  const resolveMutation = useMutation({
    mutationFn: (alertId: number) => alertsApi.resolve(alertId),
    onMutate: (alertId) => setBusyAlertId(alertId),
    onSuccess: (updated) => {
      void queryClient.invalidateQueries({ queryKey: ['alerts'] });
      void queryClient.invalidateQueries({ queryKey: ['dashboard', 'summary'] });
      addToast({
        variant: 'success',
        title: 'Alarm Çözüldü',
        message: `${updated.title} çözüldü olarak işaretlendi.`,
      });
    },
    onError: () => {
      addToast({
        variant: 'critical',
        title: 'İşlem Başarısız',
        message: 'Alarm çözüldü olarak işaretlenemedi.',
      });
    },
    onSettled: () => setBusyAlertId(null),
  });

  const chartData = useMemo(() => {
    const sorted = [...telemetryHistory].sort(
      (a, b) => new Date(a.timestamp).getTime() - new Date(b.timestamp).getTime(),
    );
    return sorted.slice(-60).map((point) => ({
      timeLabel: new Date(point.timestamp).toLocaleTimeString('tr-TR', {
        hour: '2-digit',
        minute: '2-digit',
        second: '2-digit',
      }),
      temperature: Number(point.temperature.toFixed(1)),
      speed: Number(point.speed.toFixed(1)),
    }));
  }, [telemetryHistory]);

  const handleRefreshAll = () => {
    void refetchMachine();
    void refetchOee();
    void refetchHistory();
    void refetchDowntimes();
    void refetchAlerts();
  };

  if (!isValidId) {
    return (
      <div className="rounded-xl border border-red-200 bg-white p-6 text-center shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
        <p className="text-sm font-semibold text-red-700">Geçersiz makine kimliği.</p>
        <Link
          to="/"
          className="mt-3 inline-flex items-center gap-1.5 text-xs font-semibold text-[#047857] hover:text-[#065F46]"
        >
          <ArrowLeft className="h-3.5 w-3.5" />
          Canlı Dashboard&apos;a Dön
        </Link>
      </div>
    );
  }

  if (machineLoading && !liveState) {
    return (
      <div className="space-y-4">
        <div className="h-24 animate-pulse rounded-xl border border-[#E2E8E5] bg-white" />
        <div className="grid grid-cols-1 gap-4 md:grid-cols-2 xl:grid-cols-4">
          {Array.from({ length: 4 }).map((_, i) => (
            <div
              key={i}
              className="h-32 animate-pulse rounded-xl border border-[#E2E8E5] bg-white"
            />
          ))}
        </div>
        <div className="grid grid-cols-1 gap-4 lg:grid-cols-2">
          <div className="h-72 animate-pulse rounded-xl border border-[#E2E8E5] bg-white" />
          <div className="h-72 animate-pulse rounded-xl border border-[#E2E8E5] bg-white" />
        </div>
      </div>
    );
  }

  if (machineError && !liveState) {
    return (
      <div className="rounded-xl border border-red-200 bg-white p-8 text-center shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
        <AlertOctagon className="mx-auto h-8 w-8 text-red-600" />
        <p className="mt-2 text-sm font-semibold text-slate-900">
          Makine bilgileri yüklenemedi.
        </p>
        <Link
          to="/"
          className="mt-4 inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8E5] bg-white px-3.5 py-1.5 text-xs font-semibold text-slate-700 transition hover:border-[#047857]/40 hover:text-[#065F46]"
        >
          <ArrowLeft className="h-3.5 w-3.5" />
          Dashboard&apos;a Dön
        </Link>
      </div>
    );
  }

  const currentStatus: MachineStatus = liveState?.status ?? machine?.status ?? 'Idle';
  const statusMeta = STATUS_META[currentStatus];

  const machineCode = liveState?.machineCode ?? machine?.code ?? `#${machineId}`;
  const machineName = liveState?.machineName ?? machine?.name ?? '';
  const machineType = liveState?.machineType ?? machine?.machineType ?? '';
  const plantName = liveState?.plantName ?? machine?.plantName ?? '';
  const lineName = liveState?.productionLineName ?? machine?.productionLineName ?? '';

  const maxTempThreshold =
    liveState?.maxTemperatureThreshold ?? machine?.maxTemperatureThreshold ?? 85;
  const minSpeedThreshold =
    liveState?.minSpeedThreshold ?? machine?.minSpeedThreshold ?? 10;

  const latestPoint =
    chartData.length > 0 ? chartData[chartData.length - 1] : null;
  const liveSpeed = liveState?.speed ?? latestPoint?.speed ?? 0;
  const liveTemp = liveState?.temperature ?? latestPoint?.temperature ?? 0;

  const isHighTemp = liveTemp > maxTempThreshold;
  const isNearHighTemp = !isHighTemp && liveTemp >= maxTempThreshold * 0.9;
  const isLowSpeed = currentStatus === 'Running' && liveSpeed < minSpeedThreshold;

  const oeePercent =
    oeeReport?.metrics.oeePercent ?? liveState?.currentOeePercent ?? 0;
  const availabilityPercent =
    oeeReport?.metrics.availabilityPercent ?? liveState?.availabilityPercent ?? 0;
  const performancePercent =
    oeeReport?.metrics.performancePercent ?? liveState?.performancePercent ?? 0;
  const qualityPercent =
    oeeReport?.metrics.qualityPercent ?? liveState?.qualityPercent ?? 0;

  const goodCount = oeeReport?.metrics.goodCount ?? liveState?.producedQuantity ?? 0;
  const scrapCount = oeeReport?.metrics.scrapCount ?? liveState?.scrapQuantity ?? 0;
  const unplannedDowntimeSec = oeeReport?.metrics.unplannedDowntimeSeconds ?? 0;
  const plannedDowntimeSec = oeeReport?.metrics.plannedDowntimeSeconds ?? 0;

  const activeWo = liveState?.activeWorkOrderNumber
    ? {
        orderNumber: liveState.activeWorkOrderNumber,
        productName: liveState.productName ?? '',
        productCode: machine?.activeWorkOrderSummary?.productCode ?? '',
        targetQuantity: liveState.targetQuantity ?? 0,
        producedQuantity: liveState.producedQuantity ?? 0,
        scrapQuantity: liveState.scrapQuantity ?? 0,
        completionPercentage: liveState.completionPercentage ?? 0,
      }
    : machine?.activeWorkOrderSummary
      ? {
          orderNumber: machine.activeWorkOrderSummary.orderNumber,
          productName: machine.activeWorkOrderSummary.productName,
          productCode: machine.activeWorkOrderSummary.productCode,
          targetQuantity: machine.activeWorkOrderSummary.targetQuantity,
          producedQuantity: machine.activeWorkOrderSummary.producedQuantity,
          scrapQuantity: machine.activeWorkOrderSummary.scrapQuantity,
          completionPercentage: machine.activeWorkOrderSummary.completionPercentage,
        }
      : null;

  const woProgress = Math.max(0, Math.min(100, activeWo?.completionPercentage ?? 0));

  return (
    <div className="space-y-6">
      {/* Header Bar */}
      <div className="rounded-xl border border-[#E2E8E5] bg-white p-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)] lg:p-5">
        <div className="flex flex-col gap-4 xl:flex-row xl:items-center xl:justify-between">
          <div className="space-y-2">
            {/* Breadcrumb & Back */}
            <div className="flex flex-wrap items-center gap-2 text-xs text-slate-500">
              <Link
                to="/"
                className="inline-flex items-center gap-1 rounded-md border border-[#E2E8E5] bg-[#F8FAF9] px-2.5 py-1 font-semibold text-slate-700 transition hover:border-[#047857]/40 hover:bg-[#ECFDF5] hover:text-[#065F46]"
              >
                <ArrowLeft className="h-3.5 w-3.5" />
                Dashboard
              </Link>
              <ChevronRight className="h-3.5 w-3.5 text-slate-400" />
              <span>{plantName}</span>
              <ChevronRight className="h-3.5 w-3.5 text-slate-400" />
              <span className="font-medium text-slate-700">{lineName}</span>
            </div>

            {/* Machine Title + Status */}
            <div className="flex flex-wrap items-center gap-3">
              <div className="flex items-center gap-2.5">
                <span className={`h-3 w-3 rounded-full ${statusMeta.dot}`} />
                <h1 className="font-mono text-xl font-bold tracking-tight text-slate-900">
                  {machineCode}
                </h1>
              </div>
              <span className="text-base font-semibold text-slate-700">
                {machineName}
              </span>
              {machineType && (
                <span className="inline-flex items-center gap-1 rounded-md border border-[#E2E8E5] bg-[#F4F7F5] px-2 py-0.5 text-[11px] font-medium text-slate-600">
                  <Cpu className="h-3 w-3 text-[#047857]" />
                  {machineType}
                </span>
              )}
              <span
                className={`rounded-md border px-2.5 py-0.5 text-xs font-semibold ${statusMeta.badge}`}
              >
                {statusMeta.label}
              </span>
            </div>
          </div>

          {/* Manual Status Change Controls + Refresh */}
          <div className="flex flex-wrap items-center gap-2">
            <div className="flex flex-wrap items-center gap-1 rounded-lg border border-[#E2E8E5] bg-[#F4F7F5] p-1">
              <span className="px-2 text-[10px] font-semibold uppercase tracking-wider text-slate-500">
                Durum:
              </span>
              {ALL_STATUSES.map((st) => {
                const isCurrent = currentStatus === st;
                const meta = STATUS_META[st];
                return (
                  <button
                    key={st}
                    type="button"
                    disabled={statusMutation.isPending || isCurrent}
                    onClick={() => statusMutation.mutate(st)}
                    className={`inline-flex items-center gap-1.5 rounded-md border px-2.5 py-1 text-xs font-semibold transition ${
                      isCurrent
                        ? meta.activeBtn
                        : 'border-transparent text-slate-600 hover:bg-white hover:text-slate-900 disabled:opacity-50'
                    }`}
                  >
                    <span
                      className={`h-1.5 w-1.5 rounded-full ${
                        st === 'Running'
                          ? 'bg-[#059669]'
                          : st === 'Idle'
                            ? 'bg-[#D97706]'
                            : st === 'Down'
                              ? 'bg-[#DC2626]'
                              : 'bg-[#0284C7]'
                      }`}
                    />
                    {meta.label}
                  </button>
                );
              })}
            </div>

            <button
              type="button"
              onClick={handleRefreshAll}
              className="inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8E5] bg-white px-3 py-2 text-xs font-semibold text-slate-700 shadow-[0_1px_2px_rgba(15,23,42,0.04)] transition hover:border-[#047857]/40 hover:bg-[#ECFDF5]/60 hover:text-[#065F46]"
            >
              <RefreshCw className="h-3.5 w-3.5" />
              Yenile
            </button>
          </div>
        </div>
      </div>

      {/* Top Live Telemetry & OEE KPIs */}
      <div className="grid grid-cols-1 gap-4 lg:grid-cols-12">
        {/* Live Speed Card */}
        <div
          className={`rounded-xl border p-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)] lg:col-span-3 ${
            isLowSpeed
              ? 'border-amber-300 bg-amber-50/70'
              : 'border-[#E2E8E5] bg-white'
          }`}
        >
          <div className="flex items-center justify-between">
            <span className="text-xs font-semibold uppercase tracking-wider text-slate-500">
              Anlık Hız
            </span>
            <Gauge
              className={`h-4 w-4 ${isLowSpeed ? 'text-amber-600' : 'text-[#047857]'}`}
            />
          </div>
          <div className="mt-3 flex items-baseline gap-2">
            <span
              className={`font-mono tabular-nums text-3xl font-bold ${
                isLowSpeed ? 'text-amber-800' : 'text-slate-900'
              }`}
            >
              {liveSpeed.toFixed(1)}
            </span>
            <span className="text-xs text-slate-500">devir/dk</span>
          </div>
          <div className="mt-3 flex items-center justify-between border-t border-[#E2E8E5] pt-2.5 text-[11px]">
            <span className="text-slate-500">Min. Hız Eşiği</span>
            <span
              className={`font-mono tabular-nums font-semibold ${
                isLowSpeed ? 'text-amber-800' : 'text-slate-700'
              }`}
            >
              {minSpeedThreshold}
            </span>
          </div>
          {isLowSpeed && (
            <div className="mt-2 flex items-center gap-1.5 rounded-md border border-amber-300 bg-amber-100/70 px-2 py-1 text-[11px] font-semibold text-amber-800">
              <AlertTriangle className="h-3.5 w-3.5 shrink-0" />
              Düşük hız uyarısı
            </div>
          )}
        </div>

        {/* Live Temperature Card */}
        <div
          className={`rounded-xl border p-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)] lg:col-span-3 ${
            isHighTemp
              ? 'border-red-300 bg-red-50/80'
              : isNearHighTemp
                ? 'border-amber-300 bg-amber-50/70'
                : 'border-[#E2E8E5] bg-white'
          }`}
        >
          <div className="flex items-center justify-between">
            <span className="text-xs font-semibold uppercase tracking-wider text-slate-500">
              Anlık Sıcaklık
            </span>
            {isHighTemp ? (
              <Flame className="h-4 w-4 animate-pulse text-red-600" />
            ) : (
              <Thermometer className="h-4 w-4 text-slate-500" />
            )}
          </div>
          <div className="mt-3 flex items-baseline gap-2">
            <span
              className={`font-mono tabular-nums text-3xl font-bold ${
                isHighTemp
                  ? 'text-red-700'
                  : isNearHighTemp
                    ? 'text-amber-700'
                    : 'text-slate-900'
              }`}
            >
              {liveTemp.toFixed(1)}°C
            </span>
          </div>
          <div className="mt-3 flex items-center justify-between border-t border-[#E2E8E5] pt-2.5 text-[11px]">
            <span className="text-slate-500">Maks. Sıcaklık Eşiği</span>
            <span
              className={`font-mono tabular-nums font-semibold ${
                isHighTemp ? 'text-red-700' : 'text-slate-700'
              }`}
            >
              {maxTempThreshold}°C
            </span>
          </div>
          {isHighTemp && (
            <div className="mt-2 flex items-center gap-1.5 rounded-md border border-red-300 bg-red-100/70 px-2 py-1 text-[11px] font-semibold text-red-800">
              <Flame className="h-3.5 w-3.5 shrink-0" />
              Kritik sıcaklık eşiği aşıldı!
            </div>
          )}
        </div>

        {/* OEE Breakdown Panel */}
        <div className="rounded-xl border border-[#E2E8E5] bg-white p-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)] lg:col-span-6">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <span className="text-xs font-semibold uppercase tracking-wider text-slate-500">
              OEE Performans Kırılımı
            </span>
            <div className="flex flex-wrap items-center gap-3 text-[11px] text-slate-500">
              <span>
                Sağlam:{' '}
                <strong className="font-mono tabular-nums text-emerald-700">
                  {goodCount}
                </strong>
              </span>
              <span>
                Fire:{' '}
                <strong className="font-mono tabular-nums text-red-700">
                  {scrapCount}
                </strong>
              </span>
              <span>
                Plansız Duruş:{' '}
                <strong className="font-mono tabular-nums text-amber-700">
                  {formatMinutesShort(unplannedDowntimeSec)}
                </strong>
              </span>
              {plannedDowntimeSec > 0 && (
                <span>
                  Planlı:{' '}
                  <strong className="font-mono tabular-nums text-sky-700">
                    {formatMinutesShort(plannedDowntimeSec)}
                  </strong>
                </span>
              )}
            </div>
          </div>

          <div className="mt-3 grid grid-cols-2 gap-3 sm:grid-cols-4">
            <OeeStatTile
              label="OEE"
              value={oeePercent}
              valueClass={getOeeTextColor(oeePercent)}
              barClass={getOeeBarColor(oeePercent)}
            />
            <OeeStatTile
              label="Erişilebilirlik"
              value={availabilityPercent}
              valueClass="text-sky-700"
              barClass="bg-[#0284C7]"
            />
            <OeeStatTile
              label="Performans"
              value={performancePercent}
              valueClass="text-amber-700"
              barClass="bg-[#D97706]"
            />
            <OeeStatTile
              label="Kalite"
              value={qualityPercent}
              valueClass="text-emerald-700"
              barClass="bg-[#059669]"
            />
          </div>
        </div>
      </div>

      {/* Active Work Order Panel */}
      <div className="rounded-xl border border-[#E2E8E5] bg-white p-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div className="flex items-center gap-2">
            <ClipboardList className="h-4 w-4 text-[#047857]" />
            <h2 className="text-xs font-bold uppercase tracking-wider text-slate-700">
              Aktif İş Emri
            </h2>
          </div>
          {liveState?.lastUpdatedUtc && (
            <span className="font-mono tabular-nums text-[11px] text-slate-500">
              Son telemetri: {new Date(liveState.lastUpdatedUtc).toLocaleTimeString('tr-TR')}
            </span>
          )}
        </div>

        {activeWo ? (
          <div className="mt-3 grid grid-cols-1 gap-4 md:grid-cols-12 md:items-center">
            <div className="md:col-span-4">
              <div className="flex items-center gap-2">
                <span className="rounded border border-[#A7F3D0] bg-[#ECFDF5] px-2 py-0.5 font-mono text-xs font-bold text-[#065F46]">
                  {activeWo.orderNumber}
                </span>
                {activeWo.productCode && (
                  <span className="rounded border border-[#E2E8E5] bg-[#F4F7F5] px-1.5 py-0.5 font-mono text-[11px] text-slate-600">
                    {activeWo.productCode}
                  </span>
                )}
              </div>
              <p className="mt-1 text-xs font-medium text-slate-700">
                {activeWo.productName}
              </p>
            </div>

            <div className="md:col-span-5">
              <div className="mb-1 flex items-center justify-between text-xs">
                <span className="text-slate-500">Üretim İlerlemesi</span>
                <span className="font-mono tabular-nums font-semibold text-slate-900">
                  {activeWo.producedQuantity} / {activeWo.targetQuantity} adet (%
                  {woProgress.toFixed(1)})
                </span>
              </div>
              <div className="h-2.5 w-full overflow-hidden rounded-full bg-slate-100">
                <div
                  className="h-full rounded-full bg-[#047857] transition-all duration-500"
                  style={{ width: `${woProgress}%` }}
                />
              </div>
            </div>

            <div className="flex items-center justify-between gap-4 md:col-span-3 md:justify-end">
              <div className="text-right">
                <div className="text-[10px] font-semibold uppercase tracking-wider text-slate-500">
                  Fire Adet
                </div>
                <div className="font-mono tabular-nums text-sm font-bold text-red-700">
                  {activeWo.scrapQuantity}
                </div>
              </div>
              <div className="text-right">
                <div className="text-[10px] font-semibold uppercase tracking-wider text-slate-500">
                  Kalan
                </div>
                <div className="font-mono tabular-nums text-sm font-bold text-slate-900">
                  {Math.max(0, activeWo.targetQuantity - activeWo.producedQuantity)}
                </div>
              </div>
            </div>
          </div>
        ) : (
          <div className="mt-2 flex items-center gap-2 text-xs text-slate-500">
            <Wrench className="h-3.5 w-3.5 text-slate-400" />
            Bu makinede şu an devam eden aktif bir iş emri bulunmuyor.
          </div>
        )}
      </div>

      {/* Live Time-Series Charts */}
      <div className="grid grid-cols-1 gap-4 xl:grid-cols-2">
        {/* Chart 1: Temperature */}
        <div className="rounded-xl border border-[#E2E8E5] bg-white p-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
          <div className="mb-3 flex items-center justify-between">
            <div>
              <h2 className="flex items-center gap-2 text-sm font-bold text-slate-900">
                <Thermometer className="h-4 w-4 text-red-600" />
                Canlı Sıcaklık Grafiği (°C)
              </h2>
              <p className="text-[11px] text-slate-500">
                Son 60 telemetri noktası · Kritik eşik:{' '}
                <span className="font-mono tabular-nums font-semibold text-red-700">
                  {maxTempThreshold}°C
                </span>
              </p>
            </div>
            <span className="font-mono tabular-nums rounded-md border border-[#E2E8E5] bg-[#F8FAF9] px-2.5 py-1 text-xs font-bold text-slate-900">
              {liveTemp.toFixed(1)}°C
            </span>
          </div>

          {historyLoading ? (
            <div className="h-64 animate-pulse rounded-lg bg-[#F4F7F5]" />
          ) : chartData.length === 0 ? (
            <div className="flex h-64 items-center justify-center rounded-lg border border-dashed border-[#CBD5E1] bg-[#F4F7F5] text-xs text-slate-500">
              Henüz sıcaklık telemetrisi alınmadı.
            </div>
          ) : (
            <div className="h-64 w-full">
              <ResponsiveContainer width="100%" height="100%">
                <AreaChart
                  data={chartData}
                  margin={{ top: 10, right: 16, left: 0, bottom: 0 }}
                >
                  <defs>
                    <linearGradient id="tempGradLight" x1="0" y1="0" x2="0" y2="1">
                      <stop offset="5%" stopColor="#DC2626" stopOpacity={0.22} />
                      <stop offset="95%" stopColor="#DC2626" stopOpacity={0.02} />
                    </linearGradient>
                  </defs>
                  <CartesianGrid strokeDasharray="3 3" stroke="#E2E8E5" />
                  <XAxis
                    dataKey="timeLabel"
                    stroke="#CBD5E1"
                    tick={{ fill: '#475569', fontSize: 10 }}
                    minTickGap={24}
                  />
                  <YAxis
                    stroke="#CBD5E1"
                    tick={{ fill: '#475569', fontSize: 11 }}
                    domain={[
                      (dataMin: number) => Math.max(0, Math.floor(dataMin - 5)),
                      (dataMax: number) =>
                        Math.ceil(Math.max(dataMax, maxTempThreshold) + 8),
                    ]}
                    tickFormatter={(v: number) => `${v}°`}
                  />
                  <Tooltip
                    contentStyle={{
                      backgroundColor: '#FFFFFF',
                      borderColor: '#E2E8E5',
                      borderRadius: '0.5rem',
                      fontSize: '12px',
                      color: '#0F172A',
                      boxShadow: '0 4px 12px rgba(15, 23, 42, 0.08)',
                    }}
                    labelStyle={{ color: '#0F172A', fontWeight: 600 }}
                    formatter={(val: unknown) => [`${String(val)} °C`, 'Sıcaklık']}
                  />
                  <ReferenceLine
                    y={maxTempThreshold}
                    stroke="#DC2626"
                    strokeDasharray="6 4"
                    strokeWidth={1.5}
                    label={{
                      value: `Maks ${maxTempThreshold}°C`,
                      position: 'insideTopRight',
                      fill: '#B91C1C',
                      fontSize: 10,
                      fontWeight: 600,
                    }}
                  />
                  <Area
                    type="monotone"
                    dataKey="temperature"
                    stroke="#DC2626"
                    strokeWidth={2}
                    fill="url(#tempGradLight)"
                    isAnimationActive={false}
                  />
                </AreaChart>
              </ResponsiveContainer>
            </div>
          )}
        </div>

        {/* Chart 2: Speed */}
        <div className="rounded-xl border border-[#E2E8E5] bg-white p-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
          <div className="mb-3 flex items-center justify-between">
            <div>
              <h2 className="flex items-center gap-2 text-sm font-bold text-slate-900">
                <Gauge className="h-4 w-4 text-[#047857]" />
                Canlı Hız Grafiği
              </h2>
              <p className="text-[11px] text-slate-500">
                Son 60 telemetri noktası · Minimum eşik:{' '}
                <span className="font-mono tabular-nums font-semibold text-amber-700">
                  {minSpeedThreshold}
                </span>
              </p>
            </div>
            <span className="font-mono tabular-nums rounded-md border border-[#E2E8E5] bg-[#F8FAF9] px-2.5 py-1 text-xs font-bold text-slate-900">
              {liveSpeed.toFixed(1)}
            </span>
          </div>

          {historyLoading ? (
            <div className="h-64 animate-pulse rounded-lg bg-[#F4F7F5]" />
          ) : chartData.length === 0 ? (
            <div className="flex h-64 items-center justify-center rounded-lg border border-dashed border-[#CBD5E1] bg-[#F4F7F5] text-xs text-slate-500">
              Henüz hız telemetrisi alınmadı.
            </div>
          ) : (
            <div className="h-64 w-full">
              <ResponsiveContainer width="100%" height="100%">
                <AreaChart
                  data={chartData}
                  margin={{ top: 10, right: 16, left: 0, bottom: 0 }}
                >
                  <defs>
                    <linearGradient id="speedGradLight" x1="0" y1="0" x2="0" y2="1">
                      <stop offset="5%" stopColor="#047857" stopOpacity={0.22} />
                      <stop offset="95%" stopColor="#047857" stopOpacity={0.02} />
                    </linearGradient>
                  </defs>
                  <CartesianGrid strokeDasharray="3 3" stroke="#E2E8E5" />
                  <XAxis
                    dataKey="timeLabel"
                    stroke="#CBD5E1"
                    tick={{ fill: '#475569', fontSize: 10 }}
                    minTickGap={24}
                  />
                  <YAxis
                    stroke="#CBD5E1"
                    tick={{ fill: '#475569', fontSize: 11 }}
                    domain={[
                      0,
                      (dataMax: number) =>
                        Math.ceil(Math.max(dataMax, minSpeedThreshold) * 1.15 + 5),
                    ]}
                  />
                  <Tooltip
                    contentStyle={{
                      backgroundColor: '#FFFFFF',
                      borderColor: '#E2E8E5',
                      borderRadius: '0.5rem',
                      fontSize: '12px',
                      color: '#0F172A',
                      boxShadow: '0 4px 12px rgba(15, 23, 42, 0.08)',
                    }}
                    labelStyle={{ color: '#0F172A', fontWeight: 600 }}
                    formatter={(val: unknown) => [String(val), 'Hız']}
                  />
                  <ReferenceLine
                    y={minSpeedThreshold}
                    stroke="#D97706"
                    strokeDasharray="6 4"
                    strokeWidth={1.5}
                    label={{
                      value: `Min ${minSpeedThreshold}`,
                      position: 'insideTopRight',
                      fill: '#B45309',
                      fontSize: 10,
                      fontWeight: 600,
                    }}
                  />
                  <Area
                    type="monotone"
                    dataKey="speed"
                    stroke="#047857"
                    strokeWidth={2}
                    fill="url(#speedGradLight)"
                    isAnimationActive={false}
                  />
                </AreaChart>
              </ResponsiveContainer>
            </div>
          )}
        </div>
      </div>

      {/* Bottom Two-Column Section: Downtimes & Alerts */}
      <div className="grid grid-cols-1 gap-4 xl:grid-cols-2">
        {/* Machine Downtime History */}
        <div className="rounded-xl border border-[#E2E8E5] bg-white p-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
          <div className="mb-3 flex items-center justify-between">
            <div className="flex items-center gap-2">
              <Clock className="h-4 w-4 text-amber-600" />
              <h2 className="text-sm font-bold text-slate-900">
                Makine Duruş Geçmişi{' '}
                <span className="font-mono tabular-nums text-slate-500">
                  ({downtimes.length})
                </span>
              </h2>
            </div>
            <Link
              to="/downtimes"
              className="text-xs font-semibold text-[#047857] hover:text-[#065F46]"
            >
              Tüm Duruşlar &rarr;
            </Link>
          </div>

          {downtimesLoading ? (
            <div className="space-y-2">
              {Array.from({ length: 3 }).map((_, idx) => (
                <div key={idx} className="h-16 animate-pulse rounded-lg bg-[#F4F7F5]" />
              ))}
            </div>
          ) : downtimes.length === 0 ? (
            <div className="flex h-40 items-center justify-center rounded-lg border border-dashed border-[#CBD5E1] bg-[#F4F7F5] text-xs text-slate-500">
              Bu makineye ait kayıtlı duruş bulunmuyor.
            </div>
          ) : (
            <div className="max-h-96 space-y-2.5 overflow-y-auto pr-1">
              {downtimes.slice(0, 15).map((dt) => {
                const liveDuration = dt.isOpen
                  ? Math.max(
                      dt.durationSeconds,
                      Math.floor(
                        (nowTick - new Date(dt.startedAtUtc).getTime()) / 1000,
                      ),
                    )
                  : dt.durationSeconds;

                return (
                  <div
                    key={dt.id}
                    className={`rounded-lg border p-3 transition ${
                      dt.isOpen
                        ? 'border-red-200 bg-red-50/50'
                        : 'border-[#E2E8E5] bg-[#F8FAF9]'
                    }`}
                  >
                    <div className="flex flex-wrap items-start justify-between gap-2">
                      <div className="space-y-1">
                        <div className="flex flex-wrap items-center gap-2">
                          {dt.isOpen ? (
                            <span className="inline-flex items-center gap-1 rounded-full border border-red-200 bg-red-50 px-2 py-0.5 text-[10px] font-semibold text-red-700">
                              <span className="h-1.5 w-1.5 rounded-full bg-[#DC2626] animate-pulse" />
                              Açık
                            </span>
                          ) : (
                            <span className="rounded-full border border-[#E2E8E5] bg-white px-2 py-0.5 text-[10px] font-medium text-slate-600">
                              Kapalı
                            </span>
                          )}

                          <span className="font-mono tabular-nums text-xs font-bold text-slate-900">
                            {formatDurationHms(liveDuration)}
                          </span>

                          <span className="font-mono tabular-nums text-[11px] text-slate-500">
                            {new Date(dt.startedAtUtc).toLocaleString('tr-TR', {
                              day: '2-digit',
                              month: '2-digit',
                              hour: '2-digit',
                              minute: '2-digit',
                            })}
                          </span>
                        </div>

                        <div className="flex flex-wrap items-center gap-1.5 text-xs">
                          {dt.downtimeReasonName ? (
                            <>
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
                                {dt.downtimeReasonName}
                              </span>
                            </>
                          ) : (
                            <span className="inline-flex items-center gap-1 text-[11px] font-semibold text-amber-700">
                              <AlertTriangle className="h-3 w-3" />
                              Neden atanmadı
                            </span>
                          )}
                        </div>

                        {dt.notes && (
                          <p className="text-[11px] text-slate-600">{dt.notes}</p>
                        )}
                      </div>

                      <button
                        type="button"
                        onClick={() => setAssigningDowntime(dt)}
                        className="inline-flex shrink-0 items-center gap-1 rounded-md border border-[#E2E8E5] bg-white px-2.5 py-1 text-[11px] font-semibold text-slate-700 transition hover:border-[#047857]/40 hover:bg-[#ECFDF5] hover:text-[#065F46]"
                      >
                        <Tag className="h-3 w-3" />
                        {dt.downtimeReasonId ? 'Düzenle' : 'Neden Ata'}
                      </button>
                    </div>
                  </div>
                );
              })}
            </div>
          )}
        </div>

        {/* Machine Alerts */}
        <div className="rounded-xl border border-[#E2E8E5] bg-white p-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
          <div className="mb-3 flex items-center justify-between">
            <div className="flex items-center gap-2">
              <Bell className="h-4 w-4 text-red-600" />
              <h2 className="text-sm font-bold text-slate-900">
                Makine Alarmları{' '}
                <span className="font-mono tabular-nums text-slate-500">
                  ({alerts.length})
                </span>
              </h2>
            </div>
            <Link
              to="/alerts"
              className="text-xs font-semibold text-[#047857] hover:text-[#065F46]"
            >
              Alarm Merkezi &rarr;
            </Link>
          </div>

          {alertsLoading ? (
            <div className="space-y-2">
              {Array.from({ length: 3 }).map((_, idx) => (
                <div key={idx} className="h-16 animate-pulse rounded-lg bg-[#F4F7F5]" />
              ))}
            </div>
          ) : alerts.length === 0 ? (
            <div className="flex h-40 items-center justify-center rounded-lg border border-dashed border-[#CBD5E1] bg-[#F4F7F5] text-xs text-slate-500">
              Bu makineye ait alarm kaydı bulunmuyor.
            </div>
          ) : (
            <div className="max-h-96 space-y-2.5 overflow-y-auto pr-1">
              {alerts.slice(0, 15).map((alert) => {
                const isBusy = busyAlertId === alert.id;
                return (
                  <div
                    key={alert.id}
                    className={`rounded-lg border p-3 ${
                      alert.status === 'Active' && alert.severity === 'Critical'
                        ? 'border-red-200 bg-red-50/50'
                        : 'border-[#E2E8E5] bg-[#F8FAF9]'
                    }`}
                  >
                    <div className="flex flex-wrap items-start justify-between gap-2">
                      <div className="min-w-0 flex-1 space-y-1">
                        <div className="flex flex-wrap items-center gap-1.5">
                          <SeverityBadge severity={alert.severity} />
                          <AlertStatusBadge status={alert.status} />
                          <span className="font-mono tabular-nums text-[11px] text-slate-500">
                            {new Date(alert.createdAtUtc).toLocaleString('tr-TR', {
                              day: '2-digit',
                              month: '2-digit',
                              hour: '2-digit',
                              minute: '2-digit',
                            })}
                          </span>
                        </div>
                        <p className="text-xs font-semibold text-slate-900">
                          {alert.title}
                        </p>
                        <p className="text-[11px] text-slate-600">{alert.message}</p>
                        {alert.triggeredValue !== null && alert.thresholdValue !== null && (
                          <div className="font-mono tabular-nums text-[11px] text-slate-500">
                            Değer:{' '}
                            <span className="font-semibold text-red-700">
                              {alert.triggeredValue.toFixed(1)}
                            </span>{' '}
                            / Eşik:{' '}
                            <span className="font-semibold text-slate-700">
                              {alert.thresholdValue.toFixed(1)}
                            </span>
                          </div>
                        )}
                      </div>

                      {alert.status !== 'Resolved' && (
                        <div className="flex shrink-0 items-center gap-1.5">
                          {alert.status === 'Active' && (
                            <button
                              type="button"
                              disabled={isBusy}
                              onClick={() => acknowledgeMutation.mutate(alert.id)}
                              className="inline-flex items-center gap-1 rounded-md border border-amber-200 bg-amber-50 px-2 py-1 text-[11px] font-semibold text-amber-800 transition hover:bg-amber-100 disabled:opacity-50"
                            >
                              {isBusy ? (
                                <Loader2 className="h-3 w-3 animate-spin" />
                              ) : (
                                <Check className="h-3 w-3" />
                              )}
                              Onayla
                            </button>
                          )}
                          <button
                            type="button"
                            disabled={isBusy}
                            onClick={() => resolveMutation.mutate(alert.id)}
                            className="inline-flex items-center gap-1 rounded-md border border-emerald-200 bg-[#ECFDF5] px-2 py-1 text-[11px] font-semibold text-[#065F46] transition hover:bg-emerald-100 disabled:opacity-50"
                          >
                            {isBusy ? (
                              <Loader2 className="h-3 w-3 animate-spin" />
                            ) : (
                              <CheckCheck className="h-3 w-3" />
                            )}
                            Çözüldü
                          </button>
                        </div>
                      )}
                    </div>
                  </div>
                );
              })}
            </div>
          )}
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

function OeeStatTile({
  label,
  value,
  valueClass,
  barClass,
}: {
  label: string;
  value: number;
  valueClass: string;
  barClass: string;
}) {
  const clamped = Math.max(0, Math.min(100, value));
  return (
    <div className="rounded-lg border border-[#E2E8E5] bg-[#F8FAF9] p-3">
      <div className="text-[11px] font-medium text-slate-500">{label}</div>
      <div className={`font-mono tabular-nums mt-1 text-xl font-bold ${valueClass}`}>
        {value.toFixed(1)}%
      </div>
      <div className="mt-2 h-1.5 w-full overflow-hidden rounded-full bg-slate-200/80">
        <div
          className={`h-full rounded-full transition-all duration-500 ${barClass}`}
          style={{ width: `${clamped}%` }}
        />
      </div>
    </div>
  );
}
