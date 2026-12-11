import { useMemo, useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Activity,
  AlertOctagon,
  Building2,
  CheckCircle2,
  Cpu,
  Eye,
  Flame,
  Gauge,
  GitBranch,
  Loader2,
  Plus,
  RefreshCw,
  Shield,
  Sliders,
  Trash2,
  X,
  Zap,
} from 'lucide-react';
import {
  machinesApi,
  plantsApi,
  productionLinesApi,
  simulatorApi,
  telemetryApi,
} from '../api/endpoints';
import { getApiErrorMessage } from '../api/client';
import { useAuth } from '../auth/AuthContext';
import { useToast } from '../components/ToastContext';
import type {
  CreateMachineRequest,
  CreatePlantRequest,
  CreateProductionLineRequest,
  MachineStatus,
} from '../types/mes';

type AdminTab = 'simulator' | 'hierarchy';
type SimulatorActionScenario = 'Fault' | 'Overheat' | 'LowSpeed' | 'Recover';

const DURATION_OPTIONS = [30, 45, 90] as const;

const SCENARIO_LABELS: Record<string, { label: string; badgeClass: string }> = {
  Fault: {
    label: 'Arıza',
    badgeClass: 'border-red-200 bg-red-50 text-red-700',
  },
  Overheat: {
    label: 'Aşırı Sıcaklık',
    badgeClass: 'border-amber-200 bg-amber-50 text-amber-700',
  },
  LowSpeed: {
    label: 'Düşük Hız',
    badgeClass: 'border-sky-200 bg-sky-50 text-sky-700',
  },
  Recover: {
    label: 'Normale Döndür',
    badgeClass: 'border-emerald-200 bg-emerald-50 text-emerald-700',
  },
};

const MACHINE_STATUS_STYLE: Record<MachineStatus, { label: string; className: string }> = {
  Running: {
    label: 'Çalışıyor',
    className: 'border-emerald-200 bg-emerald-50 text-emerald-700',
  },
  Idle: {
    label: 'Boşta',
    className: 'border-amber-200 bg-amber-50 text-amber-700',
  },
  Down: {
    label: 'Arızalı',
    className: 'border-red-200 bg-red-50 text-red-700',
  },
  Maintenance: {
    label: 'Bakım',
    className: 'border-sky-200 bg-sky-50 text-sky-700',
  },
};

type DeleteTarget =
  | { type: 'plant'; id: number; name: string }
  | { type: 'line'; id: number; name: string }
  | { type: 'machine'; id: number; name: string };

function formatTimeShort(iso: string): string {
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return '—';
  return d.toLocaleTimeString('tr-TR', {
    hour: '2-digit',
    minute: '2-digit',
    second: '2-digit',
  });
}

export function AdminPage() {
  const { hasRole } = useAuth();
  const { addToast } = useToast();
  const queryClient = useQueryClient();

  const isAdmin = hasRole('Admin');

  const [activeTab, setActiveTab] = useState<AdminTab>('simulator');
  const [durationSeconds, setDurationSeconds] = useState<number>(45);
  const [triggeringKey, setTriggeringKey] = useState<string | null>(null);

  // Hierarchy selection filters
  const [selectedPlantId, setSelectedPlantId] = useState<number | null>(null);
  const [selectedLineId, setSelectedLineId] = useState<number | null>(null);

  // Creation modals
  const [openModal, setOpenModal] = useState<'plant' | 'line' | 'machine' | null>(null);
  const [deleteTarget, setDeleteTarget] = useState<DeleteTarget | null>(null);

  // Plant form
  const [plantCode, setPlantCode] = useState('');
  const [plantName, setPlantName] = useState('');
  const [plantLocation, setPlantLocation] = useState('');
  const [plantDescription, setPlantDescription] = useState('');

  // Line form
  const [linePlantId, setLinePlantId] = useState('');
  const [lineCode, setLineCode] = useState('');
  const [lineName, setLineName] = useState('');
  const [lineSectorType, setLineSectorType] = useState('Otomotiv');

  // Machine form
  const [machineLineId, setMachineLineId] = useState('');
  const [machineCode, setMachineCode] = useState('');
  const [machineName, setMachineName] = useState('');
  const [machineType, setMachineType] = useState('CNC Torna');
  const [idealCycleTimeSeconds, setIdealCycleTimeSeconds] = useState('12');
  const [maxTemperatureThreshold, setMaxTemperatureThreshold] = useState('85');
  const [minSpeedThreshold, setMinSpeedThreshold] = useState('80');
  const [maxDowntimeAlertMinutes, setMaxDowntimeAlertMinutes] = useState('10');

  // Queries
  const {
    data: liveMachines = [],
    isLoading: isLiveLoading,
    isFetching: isLiveFetching,
    refetch: refetchLive,
  } = useQuery({
    queryKey: ['telemetry', 'live'],
    queryFn: () => telemetryApi.getLive(),
    refetchInterval: 5000,
  });

  const {
    data: pendingCommands = [],
    isFetching: isPendingFetching,
    refetch: refetchPending,
  } = useQuery({
    queryKey: ['simulator', 'pending-commands'],
    queryFn: () => simulatorApi.getPendingCommands(),
    refetchInterval: 4000,
  });

  const {
    data: plants = [],
    isLoading: isPlantsLoading,
    refetch: refetchPlants,
  } = useQuery({
    queryKey: ['plants'],
    queryFn: () => plantsApi.getAll(),
  });

  const {
    data: productionLines = [],
    isLoading: isLinesLoading,
    refetch: refetchLines,
  } = useQuery({
    queryKey: ['production-lines'],
    queryFn: () => productionLinesApi.getAll(),
  });

  const {
    data: machines = [],
    isLoading: isMachinesLoading,
    refetch: refetchMachines,
  } = useQuery({
    queryKey: ['machines'],
    queryFn: () => machinesApi.getAll(),
  });

  // Filtered hierarchy lists
  const filteredLines = useMemo(() => {
    if (selectedPlantId === null) return productionLines;
    return productionLines.filter((l) => l.plantId === selectedPlantId);
  }, [productionLines, selectedPlantId]);

  const filteredMachines = useMemo(() => {
    if (selectedLineId !== null) {
      return machines.filter((m) => m.productionLineId === selectedLineId);
    }
    if (selectedPlantId !== null) {
      return machines.filter((m) => m.plantId === selectedPlantId);
    }
    return machines;
  }, [machines, selectedPlantId, selectedLineId]);

  // Combined active machines list for simulator tab
  const simulatorMachines = useMemo(() => {
    if (liveMachines.length > 0) {
      return liveMachines;
    }
    return machines
      .filter((m) => m.isActive)
      .map((m) => ({
        machineId: m.id,
        machineCode: m.code,
        machineName: m.name,
        machineType: m.machineType,
        productionLineId: m.productionLineId,
        productionLineName: m.productionLineName,
        plantId: m.plantId,
        plantName: m.plantName,
        status: m.status,
        speed: 0,
        temperature: 0,
        idealCycleTimeSeconds: m.idealCycleTimeSeconds,
        maxTemperatureThreshold: m.maxTemperatureThreshold,
        minSpeedThreshold: m.minSpeedThreshold,
        lastUpdatedUtc: m.createdAtUtc,
        activeWorkOrderId: null,
        activeWorkOrderNumber: null,
        productName: null,
        targetQuantity: null,
        producedQuantity: null,
        scrapQuantity: null,
        completionPercentage: null,
        currentOeePercent: 0,
        availabilityPercent: 0,
        performancePercent: 0,
        qualityPercent: 0,
      }));
  }, [liveMachines, machines]);

  // Mutations
  const triggerMutation = useMutation({
    mutationFn: ({
      machineId,
      scenario,
      duration,
    }: {
      machineId: number;
      scenario: SimulatorActionScenario;
      duration: number;
    }) =>
      simulatorApi.trigger({
        machineId,
        scenario,
        durationSeconds: duration,
      }),
    onMutate: ({ machineId, scenario }) => {
      setTriggeringKey(`${machineId}-${scenario}`);
    },
    onSuccess: (cmd) => {
      void queryClient.invalidateQueries({ queryKey: ['simulator', 'pending-commands'] });
      const label = SCENARIO_LABELS[cmd.scenario]?.label ?? cmd.scenario;
      addToast({
        variant: cmd.scenario === 'Recover' ? 'success' : 'warning',
        title: `Simülatör Komutu Kuyruğa Eklendi`,
        message: `${cmd.machineCode} → ${label} (${cmd.durationSeconds} sn)`,
      });
    },
    onError: (err) => {
      addToast({
        variant: 'critical',
        title: 'Simülatör Komutu Gönderilemedi',
        message: getApiErrorMessage(err),
      });
    },
    onSettled: () => {
      setTriggeringKey(null);
    },
  });

  const createPlantMutation = useMutation({
    mutationFn: (payload: CreatePlantRequest) => plantsApi.create(payload),
    onSuccess: (created) => {
      void queryClient.invalidateQueries({ queryKey: ['plants'] });
      addToast({
        variant: 'success',
        title: 'Fabrika Eklendi',
        message: `${created.code} — ${created.name} oluşturuldu.`,
      });
      setOpenModal(null);
    },
    onError: (err) => {
      addToast({
        variant: 'critical',
        title: 'Fabrika Eklenemedi',
        message: getApiErrorMessage(err),
      });
    },
  });

  const createLineMutation = useMutation({
    mutationFn: (payload: CreateProductionLineRequest) => productionLinesApi.create(payload),
    onSuccess: (created) => {
      void queryClient.invalidateQueries({ queryKey: ['production-lines'] });
      void queryClient.invalidateQueries({ queryKey: ['plants'] });
      addToast({
        variant: 'success',
        title: 'Üretim Hattı Eklendi',
        message: `${created.code} — ${created.name} oluşturuldu.`,
      });
      setOpenModal(null);
    },
    onError: (err) => {
      addToast({
        variant: 'critical',
        title: 'Üretim Hattı Eklenemedi',
        message: getApiErrorMessage(err),
      });
    },
  });

  const createMachineMutation = useMutation({
    mutationFn: (payload: CreateMachineRequest) => machinesApi.create(payload),
    onSuccess: (created) => {
      void queryClient.invalidateQueries({ queryKey: ['machines'] });
      void queryClient.invalidateQueries({ queryKey: ['production-lines'] });
      void queryClient.invalidateQueries({ queryKey: ['telemetry', 'live'] });
      addToast({
        variant: 'success',
        title: 'Makine Eklendi',
        message: `${created.code} — ${created.name} sisteme eklendi.`,
      });
      setOpenModal(null);
    },
    onError: (err) => {
      addToast({
        variant: 'critical',
        title: 'Makine Eklenemedi',
        message: getApiErrorMessage(err),
      });
    },
  });

  const deleteMutation = useMutation({
    mutationFn: async (target: DeleteTarget) => {
      if (target.type === 'plant') await plantsApi.delete(target.id);
      else if (target.type === 'line') await productionLinesApi.delete(target.id);
      else await machinesApi.delete(target.id);
    },
    onSuccess: (_, target) => {
      void queryClient.invalidateQueries({ queryKey: ['plants'] });
      void queryClient.invalidateQueries({ queryKey: ['production-lines'] });
      void queryClient.invalidateQueries({ queryKey: ['machines'] });
      void queryClient.invalidateQueries({ queryKey: ['telemetry', 'live'] });
      if (target.type === 'plant' && selectedPlantId === target.id) {
        setSelectedPlantId(null);
        setSelectedLineId(null);
      }
      if (target.type === 'line' && selectedLineId === target.id) {
        setSelectedLineId(null);
      }
      addToast({
        variant: 'success',
        title: 'Kayıt Silindi',
        message: `${target.name} başarıyla silindi.`,
      });
      setDeleteTarget(null);
    },
    onError: (err) => {
      addToast({
        variant: 'critical',
        title: 'Silme İşlemi Engellendi',
        message: getApiErrorMessage(err),
      });
      setDeleteTarget(null);
    },
  });

  // Open modal helpers
  const openCreatePlantModal = () => {
    setPlantCode('');
    setPlantName('');
    setPlantLocation('');
    setPlantDescription('');
    setOpenModal('plant');
  };

  const openCreateLineModal = () => {
    setLinePlantId(
      selectedPlantId !== null
        ? String(selectedPlantId)
        : plants[0]
          ? String(plants[0].id)
          : '',
    );
    setLineCode('');
    setLineName('');
    setLineSectorType('Otomotiv');
    setOpenModal('line');
  };

  const openCreateMachineModal = () => {
    setMachineLineId(
      selectedLineId !== null
        ? String(selectedLineId)
        : filteredLines[0]
          ? String(filteredLines[0].id)
          : productionLines[0]
            ? String(productionLines[0].id)
            : '',
    );
    setMachineCode('');
    setMachineName('');
    setMachineType('CNC Torna');
    setIdealCycleTimeSeconds('12');
    setMaxTemperatureThreshold('85');
    setMinSpeedThreshold('80');
    setMaxDowntimeAlertMinutes('10');
    setOpenModal('machine');
  };

  const handlePlantSubmit = (e: FormEvent) => {
    e.preventDefault();
    createPlantMutation.mutate({
      code: plantCode.trim(),
      name: plantName.trim(),
      location: plantLocation.trim(),
      description: plantDescription.trim() || null,
      isActive: true,
    });
  };

  const handleLineSubmit = (e: FormEvent) => {
    e.preventDefault();
    createLineMutation.mutate({
      plantId: Number(linePlantId),
      code: lineCode.trim(),
      name: lineName.trim(),
      sectorType: lineSectorType.trim(),
      isActive: true,
    });
  };

  const handleMachineSubmit = (e: FormEvent) => {
    e.preventDefault();
    createMachineMutation.mutate({
      productionLineId: Number(machineLineId),
      code: machineCode.trim(),
      name: machineName.trim(),
      machineType: machineType.trim(),
      idealCycleTimeSeconds: Number(idealCycleTimeSeconds),
      maxTemperatureThreshold: Number(maxTemperatureThreshold),
      minSpeedThreshold: Number(minSpeedThreshold),
      maxDowntimeAlertMinutes: Number(maxDowntimeAlertMinutes),
      isActive: true,
    });
  };

  return (
    <div className="space-y-6">
      {/* Header */}
      <div className="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h1 className="flex items-center gap-2.5 text-xl font-bold tracking-tight text-slate-900">
            <Sliders className="h-5 w-5 text-[#047857]" />
            Yönetim &amp; Demo Simülatörü
          </h1>
          <p className="mt-1 text-xs text-slate-500">
            Canlı IoT arıza/anomali senaryolarını tetikleyin ve fabrika-hat-makine hiyerarşisini yönetin.
          </p>
        </div>

        <div className="flex items-center gap-2">
          <span
            className={`inline-flex items-center gap-1.5 rounded-full border px-3 py-1 text-xs font-semibold ${
              isAdmin
                ? 'border-[#A7F3D0] bg-[#ECFDF5] text-[#065F46]'
                : 'border-sky-200 bg-sky-50 text-sky-800'
            }`}
          >
            {isAdmin ? <Shield className="h-3.5 w-3.5" /> : <Eye className="h-3.5 w-3.5" />}
            {isAdmin ? 'Admin — Tam Yetki' : 'Üretim Yöneticisi'}
          </span>
        </div>
      </div>

      {/* Light Tab Switcher */}
      <div className="flex flex-wrap gap-2 border-b border-[#E2E8E5] pb-3">
        <button
          type="button"
          onClick={() => setActiveTab('simulator')}
          className={`inline-flex items-center gap-2 rounded-lg border px-4 py-2 text-xs font-semibold transition ${
            activeTab === 'simulator'
              ? 'border-[#047857] bg-[#047857] text-white shadow-xs'
              : 'border-[#E2E8E5] bg-white text-slate-600 hover:border-[#047857]/40 hover:bg-[#ECFDF5]/60 hover:text-[#065F46]'
          }`}
        >
          <Zap className="h-4 w-4" />
          Demo Simülatör Kontrolü
          {pendingCommands.length > 0 && (
            <span
              className={`rounded-full px-1.5 py-0.5 font-mono text-[10px] font-bold ${
                activeTab === 'simulator'
                  ? 'bg-white/20 text-white'
                  : 'border border-amber-200 bg-amber-50 text-amber-800'
              }`}
            >
              {pendingCommands.length}
            </span>
          )}
        </button>

        <button
          type="button"
          onClick={() => setActiveTab('hierarchy')}
          className={`inline-flex items-center gap-2 rounded-lg border px-4 py-2 text-xs font-semibold transition ${
            activeTab === 'hierarchy'
              ? 'border-[#047857] bg-[#047857] text-white shadow-xs'
              : 'border-[#E2E8E5] bg-white text-slate-600 hover:border-[#047857]/40 hover:bg-[#ECFDF5]/60 hover:text-[#065F46]'
          }`}
        >
          <Building2 className="h-4 w-4" />
          Fabrika / Hat / Makine Yönetimi
        </button>
      </div>

      {/* TAB 1: SIMULATOR */}
      {activeTab === 'simulator' && (
        <div className="space-y-6">
          {/* Controls bar */}
          <div className="flex flex-wrap items-center justify-between gap-4 rounded-xl border border-[#E2E8E5] bg-white p-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
            <div className="flex flex-wrap items-center gap-3">
              <span className="text-xs font-semibold text-slate-700">Senaryo Süresi:</span>
              <div className="inline-flex rounded-lg border border-[#E2E8E5] bg-[#F4F7F5] p-1">
                {DURATION_OPTIONS.map((sec) => (
                  <button
                    key={sec}
                    type="button"
                    onClick={() => setDurationSeconds(sec)}
                    className={`rounded-md px-3 py-1 font-mono text-xs font-semibold transition ${
                      durationSeconds === sec
                        ? 'bg-[#047857] text-white shadow-xs'
                        : 'text-slate-600 hover:bg-white hover:text-slate-900'
                    }`}
                  >
                    {sec} sn
                  </button>
                ))}
              </div>
              <span className="text-[11px] text-slate-500">
                Tetiklenen senaryo süre sonunda otomatik normale döner.
              </span>
            </div>

            <button
              type="button"
              onClick={() => {
                void refetchLive();
                void refetchPending();
              }}
              disabled={isLiveFetching || isPendingFetching}
              className="inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8E5] bg-white px-3 py-1.5 text-xs font-semibold text-slate-700 transition hover:border-[#047857]/40 hover:bg-[#ECFDF5]/60 hover:text-[#065F46] disabled:opacity-60"
            >
              <RefreshCw
                className={`h-3.5 w-3.5 ${isLiveFetching ? 'animate-spin text-[#047857]' : 'text-slate-500'}`}
              />
              Yenile
            </button>
          </div>

          {/* Active Machines Grid */}
          {isLiveLoading && simulatorMachines.length === 0 ? (
            <div className="flex items-center justify-center gap-2 rounded-xl border border-[#E2E8E5] bg-white py-14 text-xs text-slate-500 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
              <Loader2 className="h-5 w-5 animate-spin text-[#047857]" />
              Aktif makineler yükleniyor...
            </div>
          ) : simulatorMachines.length === 0 ? (
            <div className="rounded-xl border border-[#E2E8E5] bg-white py-14 text-center text-xs text-slate-500 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
              Simüle edilecek aktif makine bulunamadı.
            </div>
          ) : (
            <div className="grid grid-cols-1 gap-4 lg:grid-cols-2">
              {simulatorMachines.map((m) => {
                const statusInfo = MACHINE_STATUS_STYLE[m.status];
                const isTempHigh = m.temperature > m.maxTemperatureThreshold;
                const isSpeedLow = m.status === 'Running' && m.speed < m.minSpeedThreshold;

                return (
                  <div
                    key={m.machineId}
                    className="rounded-xl border border-[#E2E8E5] bg-white p-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)] transition hover:border-[#047857]/30 hover:shadow-[0_4px_12px_rgba(15,23,42,0.06)]"
                  >
                    <div className="flex items-start justify-between gap-3">
                      <div>
                        <div className="flex items-center gap-2">
                          <Link
                            to={`/machines/${m.machineId}`}
                            className="font-mono text-sm font-bold text-[#047857] hover:underline"
                          >
                            {m.machineCode}
                          </Link>
                          <span className="text-sm font-semibold text-slate-900">
                            {m.machineName}
                          </span>
                        </div>
                        <p className="mt-0.5 text-[11px] text-slate-500">
                          {m.plantName} · {m.productionLineName} ({m.machineType})
                        </p>
                      </div>

                      <span
                        className={`rounded-full border px-2.5 py-0.5 text-[11px] font-semibold ${statusInfo.className}`}
                      >
                        {statusInfo.label}
                      </span>
                    </div>

                    {/* Live telemetry snapshot */}
                    <div className="mt-3 grid grid-cols-3 gap-2 rounded-lg border border-[#E2E8E5] bg-[#F8FAF9] p-2.5 font-mono text-xs tabular-nums">
                      <div>
                        <div className="font-sans text-[10px] font-semibold uppercase text-slate-500">
                          Sıcaklık
                        </div>
                        <div
                          className={`mt-0.5 font-bold ${isTempHigh ? 'text-red-700' : 'text-slate-900'}`}
                        >
                          {m.temperature.toFixed(1)}°C{' '}
                          <span className="text-[10px] font-normal text-slate-500">
                            /{m.maxTemperatureThreshold}°
                          </span>
                        </div>
                      </div>
                      <div>
                        <div className="font-sans text-[10px] font-semibold uppercase text-slate-500">
                          Hız
                        </div>
                        <div
                          className={`mt-0.5 font-bold ${isSpeedLow ? 'text-amber-700' : 'text-slate-900'}`}
                        >
                          {m.speed.toFixed(1)}{' '}
                          <span className="text-[10px] font-normal text-slate-500">
                            /min {m.minSpeedThreshold}
                          </span>
                        </div>
                      </div>
                      <div>
                        <div className="font-sans text-[10px] font-semibold uppercase text-slate-500">
                          Canlı OEE
                        </div>
                        <div className="mt-0.5 font-bold text-emerald-700">
                          %{m.currentOeePercent.toFixed(1)}
                        </div>
                      </div>
                    </div>

                    {/* 4 Scenario Trigger Buttons */}
                    <div className="mt-3.5 grid grid-cols-2 gap-2 sm:grid-cols-4">
                      <button
                        type="button"
                        disabled={triggeringKey === `${m.machineId}-Fault`}
                        onClick={() =>
                          triggerMutation.mutate({
                            machineId: m.machineId,
                            scenario: 'Fault',
                            duration: durationSeconds,
                          })
                        }
                        className="inline-flex items-center justify-center gap-1.5 rounded-lg border border-red-200 bg-red-50 px-2.5 py-2 text-xs font-semibold text-red-700 transition hover:bg-red-100 disabled:opacity-50"
                      >
                        {triggeringKey === `${m.machineId}-Fault` ? (
                          <Loader2 className="h-3.5 w-3.5 animate-spin" />
                        ) : (
                          <AlertOctagon className="h-3.5 w-3.5" />
                        )}
                        Arıza
                      </button>

                      <button
                        type="button"
                        disabled={triggeringKey === `${m.machineId}-Overheat`}
                        onClick={() =>
                          triggerMutation.mutate({
                            machineId: m.machineId,
                            scenario: 'Overheat',
                            duration: durationSeconds,
                          })
                        }
                        className="inline-flex items-center justify-center gap-1.5 rounded-lg border border-amber-200 bg-amber-50 px-2.5 py-2 text-xs font-semibold text-amber-800 transition hover:bg-amber-100 disabled:opacity-50"
                      >
                        {triggeringKey === `${m.machineId}-Overheat` ? (
                          <Loader2 className="h-3.5 w-3.5 animate-spin" />
                        ) : (
                          <Flame className="h-3.5 w-3.5" />
                        )}
                        Aşırı Sıcaklık
                      </button>

                      <button
                        type="button"
                        disabled={triggeringKey === `${m.machineId}-LowSpeed`}
                        onClick={() =>
                          triggerMutation.mutate({
                            machineId: m.machineId,
                            scenario: 'LowSpeed',
                            duration: durationSeconds,
                          })
                        }
                        className="inline-flex items-center justify-center gap-1.5 rounded-lg border border-sky-200 bg-sky-50 px-2.5 py-2 text-xs font-semibold text-sky-800 transition hover:bg-sky-100 disabled:opacity-50"
                      >
                        {triggeringKey === `${m.machineId}-LowSpeed` ? (
                          <Loader2 className="h-3.5 w-3.5 animate-spin" />
                        ) : (
                          <Gauge className="h-3.5 w-3.5" />
                        )}
                        Düşük Hız
                      </button>

                      <button
                        type="button"
                        disabled={triggeringKey === `${m.machineId}-Recover`}
                        onClick={() =>
                          triggerMutation.mutate({
                            machineId: m.machineId,
                            scenario: 'Recover',
                            duration: durationSeconds,
                          })
                        }
                        className="inline-flex items-center justify-center gap-1.5 rounded-lg border border-[#A7F3D0] bg-[#ECFDF5] px-2.5 py-2 text-xs font-semibold text-[#065F46] transition hover:bg-emerald-100 disabled:opacity-50"
                      >
                        {triggeringKey === `${m.machineId}-Recover` ? (
                          <Loader2 className="h-3.5 w-3.5 animate-spin" />
                        ) : (
                          <CheckCircle2 className="h-3.5 w-3.5" />
                        )}
                        Normale Döndür
                      </button>
                    </div>
                  </div>
                );
              })}
            </div>
          )}

          {/* Pending Commands Queue */}
          <div className="rounded-xl border border-[#E2E8E5] bg-white p-5 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
            <div className="mb-3 flex items-center justify-between">
              <div className="flex items-center gap-2">
                <Activity className="h-4 w-4 text-amber-600" />
                <h2 className="text-sm font-bold text-slate-900">
                  Bekleyen Simülatör Komut Kuyruğu
                </h2>
              </div>
              <span className="rounded-md border border-[#E2E8E5] bg-[#F8FAF9] px-2 py-0.5 font-mono text-[11px] font-semibold text-slate-600">
                Kuyrukta: {pendingCommands.length}
              </span>
            </div>

            {pendingCommands.length === 0 ? (
              <p className="rounded-lg border border-dashed border-[#CBD5E1] bg-[#F4F7F5] py-6 text-center text-xs text-slate-500">
                Kuyrukta bekleyen komut yok — simülatör yeni komutları birkaç saniye içinde tüketir.
              </p>
            ) : (
              <div className="overflow-x-auto rounded-lg border border-[#E2E8E5]">
                <table className="w-full text-left text-xs">
                  <thead>
                    <tr className="border-b border-[#E2E8E5] bg-[#F8FAF9] text-[11px] font-semibold uppercase tracking-wider text-slate-500">
                      <th className="px-4 py-2.5">Makine</th>
                      <th className="px-4 py-2.5">Senaryo</th>
                      <th className="px-4 py-2.5 text-right">Süre</th>
                      <th className="px-4 py-2.5 text-right">Gönderim Zamanı</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-[#E2E8E5]">
                    {pendingCommands.map((cmd, idx) => {
                      const info = SCENARIO_LABELS[cmd.scenario] ?? {
                        label: cmd.scenario,
                        badgeClass: 'border-[#E2E8E5] bg-slate-100 text-slate-700',
                      };
                      return (
                        <tr key={`${cmd.machineId}-${cmd.issuedAtUtc}-${idx}`}>
                          <td className="px-4 py-2.5 font-mono font-bold text-[#047857]">
                            {cmd.machineCode}
                          </td>
                          <td className="px-4 py-2.5">
                            <span
                              className={`inline-block rounded-full border px-2.5 py-0.5 text-[11px] font-semibold ${info.badgeClass}`}
                            >
                              {info.label}
                            </span>
                          </td>
                          <td className="px-4 py-2.5 text-right font-mono tabular-nums text-slate-700">
                            {cmd.durationSeconds} sn
                          </td>
                          <td className="px-4 py-2.5 text-right font-mono tabular-nums text-slate-500">
                            {formatTimeShort(cmd.issuedAtUtc)}
                          </td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        </div>
      )}

      {/* TAB 2: PLANT / LINE / MACHINE HIERARCHY */}
      {activeTab === 'hierarchy' && (
        <div className="space-y-4">
          {!isAdmin && (
            <div className="flex items-center gap-2.5 rounded-xl border border-sky-200 bg-sky-50 px-4 py-3 text-xs text-sky-900">
              <Eye className="h-4 w-4 shrink-0 text-sky-700" />
              <span>
                Üretim Yöneticisi rolü ile tesis hiyerarşisini salt okunur görüntülüyorsunuz.
                Ekleme ve silme işlemleri yalnızca <strong>Admin</strong> yetkisiyle yapılabilir.
              </span>
            </div>
          )}

          <div className="flex items-center justify-end">
            <button
              type="button"
              onClick={() => {
                void refetchPlants();
                void refetchLines();
                void refetchMachines();
              }}
              className="inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8E5] bg-white px-3 py-1.5 text-xs font-semibold text-slate-700 shadow-[0_1px_2px_rgba(15,23,42,0.04)] transition hover:border-[#047857]/40 hover:bg-[#ECFDF5]/60 hover:text-[#065F46]"
            >
              <RefreshCw className="h-3.5 w-3.5" />
              Listeleri Yenile
            </button>
          </div>

          <div className="grid grid-cols-1 gap-4 xl:grid-cols-3">
            {/* Column 1: Plants */}
            <div className="flex flex-col rounded-xl border border-[#E2E8E5] bg-white shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
              <div className="flex items-center justify-between border-b border-[#E2E8E5] bg-[#F8FAF9] px-4 py-3">
                <div className="flex items-center gap-2">
                  <Building2 className="h-4 w-4 text-[#047857]" />
                  <h2 className="text-xs font-bold uppercase tracking-wider text-slate-800">
                    Fabrikalar{' '}
                    <span className="font-mono text-slate-500">({plants.length})</span>
                  </h2>
                </div>
                {isAdmin && (
                  <button
                    type="button"
                    onClick={openCreatePlantModal}
                    className="inline-flex items-center gap-1 rounded-md bg-[#047857] px-2.5 py-1 text-[11px] font-semibold text-white transition hover:bg-[#065F46]"
                  >
                    <Plus className="h-3.5 w-3.5" />
                    Ekle
                  </button>
                )}
              </div>

              <div className="space-y-1.5 p-2.5">
                {selectedPlantId !== null && (
                  <button
                    type="button"
                    onClick={() => {
                      setSelectedPlantId(null);
                      setSelectedLineId(null);
                    }}
                    className="mb-1 w-full rounded-lg border border-[#E2E8E5] bg-[#F4F7F5] px-3 py-1.5 text-left text-[11px] font-semibold text-slate-700 transition hover:bg-slate-100"
                  >
                    ← Tüm Fabrikaları Göster
                  </button>
                )}

                {isPlantsLoading ? (
                  <div className="py-8 text-center text-xs text-slate-500">Yükleniyor...</div>
                ) : plants.length === 0 ? (
                  <div className="py-8 text-center text-xs text-slate-500">Fabrika bulunamadı.</div>
                ) : (
                  plants.map((p) => {
                    const isSelected = selectedPlantId === p.id;
                    return (
                      <div
                        key={p.id}
                        className={`flex items-start justify-between gap-2 rounded-lg border p-3 transition ${
                          isSelected
                            ? 'border-emerald-300 bg-[#ECFDF5]'
                            : 'border-transparent hover:border-[#E2E8E5] hover:bg-[#F8FAF9]'
                        }`}
                      >
                        <button
                          type="button"
                          onClick={() => {
                            setSelectedPlantId(isSelected ? null : p.id);
                            setSelectedLineId(null);
                          }}
                          className="min-w-0 flex-1 text-left"
                        >
                          <div className="flex items-center gap-2">
                            <span className="font-mono text-xs font-bold text-[#047857]">
                              {p.code}
                            </span>
                            <span className="truncate text-xs font-semibold text-slate-900">
                              {p.name}
                            </span>
                          </div>
                          <p className="mt-0.5 text-[11px] text-slate-500">
                            {p.location} · {p.lineCount} hat
                          </p>
                        </button>

                        {isAdmin && (
                          <button
                            type="button"
                            onClick={() =>
                              setDeleteTarget({
                                type: 'plant',
                                id: p.id,
                                name: `${p.code} — ${p.name}`,
                              })
                            }
                            title="Fabrikayı Sil"
                            className="rounded-md p-1.5 text-slate-400 transition hover:bg-red-50 hover:text-red-700"
                          >
                            <Trash2 className="h-3.5 w-3.5" />
                          </button>
                        )}
                      </div>
                    );
                  })
                )}
              </div>
            </div>

            {/* Column 2: Production Lines */}
            <div className="flex flex-col rounded-xl border border-[#E2E8E5] bg-white shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
              <div className="flex items-center justify-between border-b border-[#E2E8E5] bg-[#F8FAF9] px-4 py-3">
                <div className="flex items-center gap-2">
                  <GitBranch className="h-4 w-4 text-sky-700" />
                  <h2 className="text-xs font-bold uppercase tracking-wider text-slate-800">
                    Üretim Hatları{' '}
                    <span className="font-mono text-slate-500">({filteredLines.length})</span>
                  </h2>
                </div>
                {isAdmin && (
                  <button
                    type="button"
                    onClick={openCreateLineModal}
                    disabled={plants.length === 0}
                    className="inline-flex items-center gap-1 rounded-md bg-[#047857] px-2.5 py-1 text-[11px] font-semibold text-white transition hover:bg-[#065F46] disabled:opacity-50"
                  >
                    <Plus className="h-3.5 w-3.5" />
                    Ekle
                  </button>
                )}
              </div>

              <div className="space-y-1.5 p-2.5">
                {selectedLineId !== null && (
                  <button
                    type="button"
                    onClick={() => setSelectedLineId(null)}
                    className="mb-1 w-full rounded-lg border border-[#E2E8E5] bg-[#F4F7F5] px-3 py-1.5 text-left text-[11px] font-semibold text-slate-700 transition hover:bg-slate-100"
                  >
                    ← Tüm Hatları Göster
                  </button>
                )}

                {isLinesLoading ? (
                  <div className="py-8 text-center text-xs text-slate-500">Yükleniyor...</div>
                ) : filteredLines.length === 0 ? (
                  <div className="py-8 text-center text-xs text-slate-500">
                    Seçili fabrikada üretim hattı yok.
                  </div>
                ) : (
                  filteredLines.map((l) => {
                    const isSelected = selectedLineId === l.id;
                    return (
                      <div
                        key={l.id}
                        className={`flex items-start justify-between gap-2 rounded-lg border p-3 transition ${
                          isSelected
                            ? 'border-emerald-300 bg-[#ECFDF5]'
                            : 'border-transparent hover:border-[#E2E8E5] hover:bg-[#F8FAF9]'
                        }`}
                      >
                        <button
                          type="button"
                          onClick={() => setSelectedLineId(isSelected ? null : l.id)}
                          className="min-w-0 flex-1 text-left"
                        >
                          <div className="flex items-center gap-2">
                            <span className="font-mono text-xs font-bold text-[#047857]">
                              {l.code}
                            </span>
                            <span className="truncate text-xs font-semibold text-slate-900">
                              {l.name}
                            </span>
                          </div>
                          <p className="mt-0.5 text-[11px] text-slate-500">
                            {l.plantName} · {l.sectorType} · {l.machineCount} makine
                          </p>
                        </button>

                        {isAdmin && (
                          <button
                            type="button"
                            onClick={() =>
                              setDeleteTarget({
                                type: 'line',
                                id: l.id,
                                name: `${l.code} — ${l.name}`,
                              })
                            }
                            title="Üretim Hattını Sil"
                            className="rounded-md p-1.5 text-slate-400 transition hover:bg-red-50 hover:text-red-700"
                          >
                            <Trash2 className="h-3.5 w-3.5" />
                          </button>
                        )}
                      </div>
                    );
                  })
                )}
              </div>
            </div>

            {/* Column 3: Machines */}
            <div className="flex flex-col rounded-xl border border-[#E2E8E5] bg-white shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
              <div className="flex items-center justify-between border-b border-[#E2E8E5] bg-[#F8FAF9] px-4 py-3">
                <div className="flex items-center gap-2">
                  <Cpu className="h-4 w-4 text-amber-600" />
                  <h2 className="text-xs font-bold uppercase tracking-wider text-slate-800">
                    Makineler{' '}
                    <span className="font-mono text-slate-500">({filteredMachines.length})</span>
                  </h2>
                </div>
                {isAdmin && (
                  <button
                    type="button"
                    onClick={openCreateMachineModal}
                    disabled={productionLines.length === 0}
                    className="inline-flex items-center gap-1 rounded-md bg-[#047857] px-2.5 py-1 text-[11px] font-semibold text-white transition hover:bg-[#065F46] disabled:opacity-50"
                  >
                    <Plus className="h-3.5 w-3.5" />
                    Ekle
                  </button>
                )}
              </div>

              <div className="space-y-1.5 p-2.5">
                {isMachinesLoading ? (
                  <div className="py-8 text-center text-xs text-slate-500">Yükleniyor...</div>
                ) : filteredMachines.length === 0 ? (
                  <div className="py-8 text-center text-xs text-slate-500">
                    Seçili filtrede makine bulunamadı.
                  </div>
                ) : (
                  filteredMachines.map((m) => {
                    const statusStyle = MACHINE_STATUS_STYLE[m.status];
                    return (
                      <div
                        key={m.id}
                        className="flex items-start justify-between gap-2 rounded-lg border border-transparent p-3 transition hover:border-[#E2E8E5] hover:bg-[#F8FAF9]"
                      >
                        <div className="min-w-0 flex-1">
                          <div className="flex flex-wrap items-center gap-2">
                            <Link
                              to={`/machines/${m.id}`}
                              className="font-mono text-xs font-bold text-[#047857] hover:underline"
                            >
                              {m.code}
                            </Link>
                            <span className="truncate text-xs font-semibold text-slate-900">
                              {m.name}
                            </span>
                            <span
                              className={`rounded-full border px-1.5 py-0.5 text-[10px] font-semibold ${statusStyle.className}`}
                            >
                              {statusStyle.label}
                            </span>
                          </div>
                          <p className="mt-0.5 text-[11px] text-slate-500">
                            {m.productionLineName} · {m.machineType}
                          </p>
                          <div className="mt-1.5 flex flex-wrap gap-1.5 font-mono text-[10px] tabular-nums text-slate-600">
                            <span className="rounded border border-[#E2E8E5] bg-[#F4F7F5] px-1.5 py-0.5">
                              Çevrim: {m.idealCycleTimeSeconds}s
                            </span>
                            <span className="rounded border border-[#E2E8E5] bg-[#F4F7F5] px-1.5 py-0.5">
                              MaxT: {m.maxTemperatureThreshold}°C
                            </span>
                            <span className="rounded border border-[#E2E8E5] bg-[#F4F7F5] px-1.5 py-0.5">
                              MinHız: {m.minSpeedThreshold}
                            </span>
                            <span className="rounded border border-[#E2E8E5] bg-[#F4F7F5] px-1.5 py-0.5">
                              DuruşAlarm: {m.maxDowntimeAlertMinutes}dk
                            </span>
                          </div>
                        </div>

                        {isAdmin && (
                          <button
                            type="button"
                            onClick={() =>
                              setDeleteTarget({
                                type: 'machine',
                                id: m.id,
                                name: `${m.code} — ${m.name}`,
                              })
                            }
                            title="Makineyi Sil"
                            className="rounded-md p-1.5 text-slate-400 transition hover:bg-red-50 hover:text-red-700"
                          >
                            <Trash2 className="h-3.5 w-3.5" />
                          </button>
                        )}
                      </div>
                    );
                  })
                )}
              </div>
            </div>
          </div>
        </div>
      )}

      {/* CREATE PLANT MODAL */}
      {openModal === 'plant' && isAdmin && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/45 p-4 backdrop-blur-xs">
          <div className="w-full max-w-md overflow-hidden rounded-xl border border-[#E2E8E5] bg-white shadow-[0_20px_50px_-12px_rgba(15,23,42,0.22)]">
            <div className="flex items-center justify-between border-b border-[#E2E8E5] px-5 py-4">
              <h2 className="text-sm font-bold text-slate-900">Yeni Fabrika Ekle</h2>
              <button
                type="button"
                onClick={() => setOpenModal(null)}
                className="rounded-lg p-1 text-slate-400 hover:bg-slate-100 hover:text-slate-700"
              >
                <X className="h-4 w-4" />
              </button>
            </div>
            <form onSubmit={handlePlantSubmit} className="space-y-3.5 p-5">
              <div>
                <label className="mb-1 block text-xs font-semibold text-slate-700">
                  Fabrika Kodu *
                </label>
                <input
                  type="text"
                  required
                  value={plantCode}
                  onChange={(e) => setPlantCode(e.target.value)}
                  placeholder="PLT-IST-02"
                  className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 font-mono text-xs text-slate-900 outline-none focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20"
                />
              </div>
              <div>
                <label className="mb-1 block text-xs font-semibold text-slate-700">
                  Fabrika Adı *
                </label>
                <input
                  type="text"
                  required
                  value={plantName}
                  onChange={(e) => setPlantName(e.target.value)}
                  placeholder="Gebze Metal İşleme Tesisi"
                  className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-xs text-slate-900 outline-none focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20"
                />
              </div>
              <div>
                <label className="mb-1 block text-xs font-semibold text-slate-700">
                  Lokasyon *
                </label>
                <input
                  type="text"
                  required
                  value={plantLocation}
                  onChange={(e) => setPlantLocation(e.target.value)}
                  placeholder="Kocaeli / Gebze OSB"
                  className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-xs text-slate-900 outline-none focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20"
                />
              </div>
              <div>
                <label className="mb-1 block text-xs font-semibold text-slate-700">
                  Açıklama
                </label>
                <input
                  type="text"
                  value={plantDescription}
                  onChange={(e) => setPlantDescription(e.target.value)}
                  placeholder="Opsiyonel açıklama"
                  className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-xs text-slate-900 outline-none focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20"
                />
              </div>
              <div className="flex justify-end gap-2 border-t border-[#E2E8E5] pt-4">
                <button
                  type="button"
                  onClick={() => setOpenModal(null)}
                  className="rounded-lg border border-[#E2E8E5] bg-white px-3.5 py-2 text-xs font-semibold text-slate-700 transition hover:bg-slate-50"
                >
                  Vazgeç
                </button>
                <button
                  type="submit"
                  disabled={createPlantMutation.isPending}
                  className="inline-flex items-center gap-1.5 rounded-lg bg-[#047857] px-4 py-2 text-xs font-semibold text-white shadow-xs transition hover:bg-[#065F46] disabled:opacity-60"
                >
                  {createPlantMutation.isPending && (
                    <Loader2 className="h-3.5 w-3.5 animate-spin" />
                  )}
                  Kaydet
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* CREATE PRODUCTION LINE MODAL */}
      {openModal === 'line' && isAdmin && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/45 p-4 backdrop-blur-xs">
          <div className="w-full max-w-md overflow-hidden rounded-xl border border-[#E2E8E5] bg-white shadow-[0_20px_50px_-12px_rgba(15,23,42,0.22)]">
            <div className="flex items-center justify-between border-b border-[#E2E8E5] px-5 py-4">
              <h2 className="text-sm font-bold text-slate-900">Yeni Üretim Hattı Ekle</h2>
              <button
                type="button"
                onClick={() => setOpenModal(null)}
                className="rounded-lg p-1 text-slate-400 hover:bg-slate-100 hover:text-slate-700"
              >
                <X className="h-4 w-4" />
              </button>
            </div>
            <form onSubmit={handleLineSubmit} className="space-y-3.5 p-5">
              <div>
                <label className="mb-1 block text-xs font-semibold text-slate-700">
                  Fabrika *
                </label>
                <select
                  required
                  value={linePlantId}
                  onChange={(e) => setLinePlantId(e.target.value)}
                  className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-xs text-slate-900 outline-none focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20"
                >
                  <option value="">Fabrika seçin...</option>
                  {plants.map((p) => (
                    <option key={p.id} value={p.id}>
                      {p.code} — {p.name}
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label className="mb-1 block text-xs font-semibold text-slate-700">
                  Hat Kodu *
                </label>
                <input
                  type="text"
                  required
                  value={lineCode}
                  onChange={(e) => setLineCode(e.target.value)}
                  placeholder="LINE-CNC-02"
                  className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 font-mono text-xs text-slate-900 outline-none focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20"
                />
              </div>
              <div>
                <label className="mb-1 block text-xs font-semibold text-slate-700">
                  Hat Adı *
                </label>
                <input
                  type="text"
                  required
                  value={lineName}
                  onChange={(e) => setLineName(e.target.value)}
                  placeholder="Hassas Talaşlı İmalat Hattı 2"
                  className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-xs text-slate-900 outline-none focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20"
                />
              </div>
              <div>
                <label className="mb-1 block text-xs font-semibold text-slate-700">
                  Sektör Tipi *
                </label>
                <input
                  type="text"
                  required
                  value={lineSectorType}
                  onChange={(e) => setLineSectorType(e.target.value)}
                  placeholder="Otomotiv / Metal / Plastik"
                  className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-xs text-slate-900 outline-none focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20"
                />
              </div>
              <div className="flex justify-end gap-2 border-t border-[#E2E8E5] pt-4">
                <button
                  type="button"
                  onClick={() => setOpenModal(null)}
                  className="rounded-lg border border-[#E2E8E5] bg-white px-3.5 py-2 text-xs font-semibold text-slate-700 transition hover:bg-slate-50"
                >
                  Vazgeç
                </button>
                <button
                  type="submit"
                  disabled={createLineMutation.isPending}
                  className="inline-flex items-center gap-1.5 rounded-lg bg-[#047857] px-4 py-2 text-xs font-semibold text-white shadow-xs transition hover:bg-[#065F46] disabled:opacity-60"
                >
                  {createLineMutation.isPending && (
                    <Loader2 className="h-3.5 w-3.5 animate-spin" />
                  )}
                  Kaydet
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* CREATE MACHINE MODAL */}
      {openModal === 'machine' && isAdmin && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/45 p-4 backdrop-blur-xs">
          <div className="w-full max-w-lg overflow-hidden rounded-xl border border-[#E2E8E5] bg-white shadow-[0_20px_50px_-12px_rgba(15,23,42,0.22)]">
            <div className="flex items-center justify-between border-b border-[#E2E8E5] px-5 py-4">
              <h2 className="text-sm font-bold text-slate-900">Yeni Makine Ekle</h2>
              <button
                type="button"
                onClick={() => setOpenModal(null)}
                className="rounded-lg p-1 text-slate-400 hover:bg-slate-100 hover:text-slate-700"
              >
                <X className="h-4 w-4" />
              </button>
            </div>
            <form onSubmit={handleMachineSubmit} className="space-y-3.5 p-5">
              <div>
                <label className="mb-1 block text-xs font-semibold text-slate-700">
                  Üretim Hattı *
                </label>
                <select
                  required
                  value={machineLineId}
                  onChange={(e) => setMachineLineId(e.target.value)}
                  className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-xs text-slate-900 outline-none focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20"
                >
                  <option value="">Hat seçin...</option>
                  {productionLines.map((l) => (
                    <option key={l.id} value={l.id}>
                      {l.code} — {l.name} ({l.plantName})
                    </option>
                  ))}
                </select>
              </div>

              <div className="grid grid-cols-1 gap-3.5 sm:grid-cols-2">
                <div>
                  <label className="mb-1 block text-xs font-semibold text-slate-700">
                    Makine Kodu *
                  </label>
                  <input
                    type="text"
                    required
                    value={machineCode}
                    onChange={(e) => setMachineCode(e.target.value)}
                    placeholder="CNC-09"
                    className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 font-mono text-xs text-slate-900 outline-none focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20"
                  />
                </div>
                <div>
                  <label className="mb-1 block text-xs font-semibold text-slate-700">
                    Makine Tipi *
                  </label>
                  <input
                    type="text"
                    required
                    value={machineType}
                    onChange={(e) => setMachineType(e.target.value)}
                    placeholder="CNC Torna / Enjeksiyon Pres"
                    className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-xs text-slate-900 outline-none focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20"
                  />
                </div>
              </div>

              <div>
                <label className="mb-1 block text-xs font-semibold text-slate-700">
                  Makine Adı *
                </label>
                <input
                  type="text"
                  required
                  value={machineName}
                  onChange={(e) => setMachineName(e.target.value)}
                  placeholder="5 Eksen CNC İşleme Merkezi #9"
                  className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-xs text-slate-900 outline-none focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20"
                />
              </div>

              <div className="grid grid-cols-2 gap-3.5">
                <div>
                  <label className="mb-1 block text-xs font-semibold text-slate-700">
                    İdeal Çevrim Süresi (sn) *
                  </label>
                  <input
                    type="number"
                    min={0.1}
                    step={0.1}
                    required
                    value={idealCycleTimeSeconds}
                    onChange={(e) => setIdealCycleTimeSeconds(e.target.value)}
                    className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 font-mono text-xs tabular-nums text-slate-900 outline-none focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20"
                  />
                </div>
                <div>
                  <label className="mb-1 block text-xs font-semibold text-slate-700">
                    Max Sıcaklık Eşiği (°C) *
                  </label>
                  <input
                    type="number"
                    min={1}
                    step={0.5}
                    required
                    value={maxTemperatureThreshold}
                    onChange={(e) => setMaxTemperatureThreshold(e.target.value)}
                    className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 font-mono text-xs tabular-nums text-slate-900 outline-none focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20"
                  />
                </div>
                <div>
                  <label className="mb-1 block text-xs font-semibold text-slate-700">
                    Min Hız Eşiği *
                  </label>
                  <input
                    type="number"
                    min={0}
                    step={1}
                    required
                    value={minSpeedThreshold}
                    onChange={(e) => setMinSpeedThreshold(e.target.value)}
                    className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 font-mono text-xs tabular-nums text-slate-900 outline-none focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20"
                  />
                </div>
                <div>
                  <label className="mb-1 block text-xs font-semibold text-slate-700">
                    Max Duruş Alarmı (dk) *
                  </label>
                  <input
                    type="number"
                    min={1}
                    step={1}
                    required
                    value={maxDowntimeAlertMinutes}
                    onChange={(e) => setMaxDowntimeAlertMinutes(e.target.value)}
                    className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 font-mono text-xs tabular-nums text-slate-900 outline-none focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20"
                  />
                </div>
              </div>

              <div className="flex justify-end gap-2 border-t border-[#E2E8E5] pt-4">
                <button
                  type="button"
                  onClick={() => setOpenModal(null)}
                  className="rounded-lg border border-[#E2E8E5] bg-white px-3.5 py-2 text-xs font-semibold text-slate-700 transition hover:bg-slate-50"
                >
                  Vazgeç
                </button>
                <button
                  type="submit"
                  disabled={createMachineMutation.isPending}
                  className="inline-flex items-center gap-1.5 rounded-lg bg-[#047857] px-4 py-2 text-xs font-semibold text-white shadow-xs transition hover:bg-[#065F46] disabled:opacity-60"
                >
                  {createMachineMutation.isPending && (
                    <Loader2 className="h-3.5 w-3.5 animate-spin" />
                  )}
                  Makine Ekle
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* DELETE CONFIRMATION MODAL */}
      {deleteTarget && isAdmin && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/45 p-4 backdrop-blur-xs">
          <div className="w-full max-w-md rounded-xl border border-[#E2E8E5] bg-white p-5 shadow-[0_20px_50px_-12px_rgba(15,23,42,0.22)]">
            <h3 className="text-base font-bold text-slate-900">Silme Onayı</h3>
            <p className="mt-2 text-xs leading-relaxed text-slate-600">
              <strong className="font-mono text-red-700">{deleteTarget.name}</strong> kaydını silmek
              istediğinize emin misiniz? Aktif iş emri veya bağlı kayıt varsa işlem backend
              tarafından reddedilecektir.
            </p>
            <div className="mt-5 flex justify-end gap-2.5">
              <button
                type="button"
                onClick={() => setDeleteTarget(null)}
                className="rounded-lg border border-[#E2E8E5] bg-white px-3.5 py-2 text-xs font-semibold text-slate-700 transition hover:bg-slate-50"
              >
                Vazgeç
              </button>
              <button
                type="button"
                disabled={deleteMutation.isPending}
                onClick={() => deleteMutation.mutate(deleteTarget)}
                className="inline-flex items-center gap-1.5 rounded-lg bg-[#DC2626] px-4 py-2 text-xs font-semibold text-white shadow-xs transition hover:bg-red-700 disabled:opacity-60"
              >
                {deleteMutation.isPending && <Loader2 className="h-3.5 w-3.5 animate-spin" />}
                Sil
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
