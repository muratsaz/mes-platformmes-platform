import { useMemo, useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  CheckCircle2,
  ClipboardList,
  Clock,
  ExternalLink,
  Loader2,
  Play,
  Plus,
  RefreshCw,
  Trash2,
  X,
  XCircle,
} from 'lucide-react';
import { machinesApi, shiftsApi, workOrdersApi } from '../api/endpoints';
import { getApiErrorMessage } from '../api/client';
import { useAuth } from '../auth/AuthContext';
import { useToast } from '../components/ToastContext';
import type { CreateWorkOrderRequest, WorkOrderDto, WorkOrderStatus } from '../types/mes';

const STATUS_OPTIONS: Array<{ value: WorkOrderStatus; label: string }> = [
  { value: 'Planned', label: 'Planlandı' },
  { value: 'InProgress', label: 'Devam Ediyor' },
  { value: 'Completed', label: 'Tamamlandı' },
  { value: 'Cancelled', label: 'İptal Edildi' },
];

const STATUS_BADGE_MAP: Record<
  WorkOrderStatus,
  { label: string; className: string; dotClassName: string }
> = {
  Planned: {
    label: 'Planlandı',
    className: 'border-amber-200 bg-amber-50 text-amber-700',
    dotClassName: 'bg-[#D97706]',
  },
  InProgress: {
    label: 'Devam Ediyor',
    className: 'border-sky-200 bg-sky-50 text-sky-700',
    dotClassName: 'bg-[#0284C7] animate-pulse',
  },
  Completed: {
    label: 'Tamamlandı',
    className: 'border-emerald-200 bg-emerald-50 text-emerald-700',
    dotClassName: 'bg-[#059669]',
  },
  Cancelled: {
    label: 'İptal',
    className: 'border-red-200 bg-red-50 text-red-700',
    dotClassName: 'bg-[#DC2626]',
  },
};

function toDateTimeLocalValue(date: Date): string {
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

function formatDateTimeShort(iso: string): string {
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return '—';
  return d.toLocaleString('tr-TR', {
    day: '2-digit',
    month: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
  });
}

function generateDefaultOrderNumber(): string {
  const now = new Date();
  const y = now.getFullYear();
  const m = String(now.getMonth() + 1).padStart(2, '0');
  const d = String(now.getDate()).padStart(2, '0');
  const rand = String(Math.floor(100 + Math.random() * 900));
  return `WO-${y}${m}${d}-${rand}`;
}

export function WorkOrdersPage() {
  const { hasRole } = useAuth();
  const { addToast } = useToast();
  const queryClient = useQueryClient();

  const canManageWorkOrders = hasRole('Admin', 'ProductionManager');

  // Filters
  const [selectedMachineId, setSelectedMachineId] = useState<number | undefined>(undefined);
  const [selectedStatus, setSelectedStatus] = useState<WorkOrderStatus | ''>('');
  const [selectedShiftId, setSelectedShiftId] = useState<number | undefined>(undefined);

  // Create modal state
  const [isCreateOpen, setIsCreateOpen] = useState(false);
  const [orderNumber, setOrderNumber] = useState('');
  const [machineId, setMachineId] = useState('');
  const [shiftId, setShiftId] = useState('');
  const [productCode, setProductCode] = useState('');
  const [productName, setProductName] = useState('');
  const [targetQuantity, setTargetQuantity] = useState('500');
  const [plannedStartLocal, setPlannedStartLocal] = useState('');
  const [plannedEndLocal, setPlannedEndLocal] = useState('');
  const [formError, setFormError] = useState<string | null>(null);

  // Delete confirmation modal state
  const [deletingOrder, setDeletingOrder] = useState<WorkOrderDto | null>(null);

  // Pending row action id
  const [pendingStatusId, setPendingStatusId] = useState<number | null>(null);

  const { data: machines = [] } = useQuery({
    queryKey: ['machines'],
    queryFn: () => machinesApi.getAll(),
    staleTime: 60000,
  });

  const { data: shifts = [] } = useQuery({
    queryKey: ['shifts'],
    queryFn: () => shiftsApi.getAll(),
    staleTime: 60000,
  });

  const {
    data: workOrders = [],
    isLoading,
    isFetching,
    refetch,
  } = useQuery({
    queryKey: [
      'work-orders',
      {
        machineId: selectedMachineId,
        status: selectedStatus || undefined,
      },
    ],
    queryFn: () =>
      workOrdersApi.getAll({
        machineId: selectedMachineId,
        status: selectedStatus || undefined,
      }),
    refetchInterval: 15000,
  });

  const visibleOrders = useMemo(() => {
    if (!selectedShiftId) return workOrders;
    return workOrders.filter((wo) => wo.shiftId === selectedShiftId);
  }, [workOrders, selectedShiftId]);

  const kpis = useMemo(() => {
    let inProgress = 0;
    let planned = 0;
    let completed = 0;
    for (const wo of visibleOrders) {
      if (wo.status === 'InProgress') inProgress += 1;
      else if (wo.status === 'Planned') planned += 1;
      else if (wo.status === 'Completed') completed += 1;
    }
    return {
      total: visibleOrders.length,
      inProgress,
      planned,
      completed,
    };
  }, [visibleOrders]);

  const statusMutation = useMutation({
    mutationFn: ({ id, status }: { id: number; status: WorkOrderStatus }) =>
      workOrdersApi.updateStatus(id, status),
    onMutate: ({ id }) => {
      setPendingStatusId(id);
    },
    onSuccess: (updated) => {
      void queryClient.invalidateQueries({ queryKey: ['work-orders'] });
      void queryClient.invalidateQueries({ queryKey: ['telemetry', 'live'] });
      addToast({
        variant: 'success',
        title: 'İş Emri Durumu Güncellendi',
        message: `${updated.orderNumber} → ${STATUS_BADGE_MAP[updated.status].label}`,
      });
    },
    onError: (err) => {
      addToast({
        variant: 'critical',
        title: 'Durum Güncellenemedi',
        message: getApiErrorMessage(err),
      });
    },
    onSettled: () => {
      setPendingStatusId(null);
    },
  });

  const createMutation = useMutation({
    mutationFn: (payload: CreateWorkOrderRequest) => workOrdersApi.create(payload),
    onSuccess: (created) => {
      void queryClient.invalidateQueries({ queryKey: ['work-orders'] });
      addToast({
        variant: 'success',
        title: 'İş Emri Oluşturuldu',
        message: `${created.orderNumber} (${created.productName}) başarıyla planlandı.`,
      });
      setIsCreateOpen(false);
    },
    onError: (err) => {
      const msg = getApiErrorMessage(err);
      setFormError(msg);
      addToast({
        variant: 'critical',
        title: 'İş Emri Oluşturulamadı',
        message: msg,
      });
    },
  });

  const deleteMutation = useMutation({
    mutationFn: (id: number) => workOrdersApi.delete(id),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['work-orders'] });
      addToast({
        variant: 'success',
        title: 'İş Emri Silindi',
        message: `${deletingOrder?.orderNumber ?? 'İş emri'} kaydı kaldırıldı.`,
      });
      setDeletingOrder(null);
    },
    onError: (err) => {
      addToast({
        variant: 'critical',
        title: 'İş Emri Silinemedi',
        message: getApiErrorMessage(err),
      });
    },
  });

  const openCreateModal = () => {
    const now = new Date();
    const eightHoursLater = new Date(now.getTime() + 8 * 60 * 60 * 1000);
    setOrderNumber(generateDefaultOrderNumber());
    setMachineId(machines[0] ? String(machines[0].id) : '');
    setShiftId('');
    setProductCode('');
    setProductName('');
    setTargetQuantity('500');
    setPlannedStartLocal(toDateTimeLocalValue(now));
    setPlannedEndLocal(toDateTimeLocalValue(eightHoursLater));
    setFormError(null);
    setIsCreateOpen(true);
  };

  const handleCreateSubmit = (e: FormEvent) => {
    e.preventDefault();
    setFormError(null);

    const trimmedOrderNo = orderNumber.trim();
    const trimmedProductCode = productCode.trim();
    const trimmedProductName = productName.trim();
    const parsedMachineId = Number(machineId);
    const parsedTarget = Number(targetQuantity);

    if (!trimmedOrderNo) {
      setFormError('İş emri numarası zorunludur.');
      return;
    }
    if (!parsedMachineId || Number.isNaN(parsedMachineId)) {
      setFormError('Lütfen bir makine seçiniz.');
      return;
    }
    if (!trimmedProductCode || !trimmedProductName) {
      setFormError('Ürün kodu ve ürün adı zorunludur.');
      return;
    }
    if (!Number.isInteger(parsedTarget) || parsedTarget <= 0) {
      setFormError('Hedef miktar pozitif bir tam sayı olmalıdır.');
      return;
    }
    if (!plannedStartLocal || !plannedEndLocal) {
      setFormError('Planlanan başlangıç ve bitiş tarihleri zorunludur.');
      return;
    }

    const startDate = new Date(plannedStartLocal);
    const endDate = new Date(plannedEndLocal);
    if (endDate <= startDate) {
      setFormError('Planlanan bitiş tarihi başlangıç tarihinden sonra olmalıdır.');
      return;
    }

    createMutation.mutate({
      orderNumber: trimmedOrderNo,
      machineId: parsedMachineId,
      shiftId: shiftId ? Number(shiftId) : null,
      productCode: trimmedProductCode,
      productName: trimmedProductName,
      targetQuantity: parsedTarget,
      plannedStartUtc: startDate.toISOString(),
      plannedEndUtc: endDate.toISOString(),
    });
  };

  const hasActiveFilters =
    selectedMachineId !== undefined || selectedStatus !== '' || selectedShiftId !== undefined;

  const clearFilters = () => {
    setSelectedMachineId(undefined);
    setSelectedStatus('');
    setSelectedShiftId(undefined);
  };

  return (
    <div className="space-y-6">
      {/* Header */}
      <div className="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h1 className="flex items-center gap-2.5 text-xl font-bold tracking-tight text-slate-900">
            <ClipboardList className="h-5 w-5 text-[#047857]" />
            İş Emirleri
          </h1>
          <p className="mt-1 text-xs text-slate-500">
            Üretim iş emirlerini planlayın, başlatın, tamamlayın ve makine bazlı ilerlemeyi canlı izleyin.
          </p>
        </div>

        <div className="flex items-center gap-2.5">
          <button
            type="button"
            onClick={() => void refetch()}
            disabled={isFetching}
            className="inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8E5] bg-white px-3.5 py-2 text-xs font-semibold text-slate-700 shadow-[0_1px_2px_rgba(15,23,42,0.04)] transition hover:border-[#047857]/40 hover:bg-[#ECFDF5]/60 hover:text-[#065F46] disabled:opacity-60"
          >
            <RefreshCw
              className={`h-3.5 w-3.5 ${isFetching ? 'animate-spin text-[#047857]' : 'text-slate-500'}`}
            />
            Yenile
          </button>

          {canManageWorkOrders && (
            <button
              type="button"
              onClick={openCreateModal}
              className="inline-flex items-center gap-1.5 rounded-lg bg-[#047857] px-3.5 py-2 text-xs font-semibold text-white shadow-xs transition hover:bg-[#065F46]"
            >
              <Plus className="h-4 w-4" />
              Yeni İş Emri
            </button>
          )}
        </div>
      </div>

      {/* 4 White KPI Cards */}
      <div className="grid grid-cols-2 gap-3.5 lg:grid-cols-4">
        <div className="rounded-xl border border-[#E2E8E5] bg-white p-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
          <div className="flex items-center justify-between">
            <span className="text-[11px] font-semibold uppercase tracking-wider text-slate-500">
              Toplam İş Emri
            </span>
            <ClipboardList className="h-4 w-4 text-slate-400" />
          </div>
          <p className="mt-2 font-mono text-2xl font-bold tabular-nums text-slate-900">
            {kpis.total}
          </p>
        </div>

        <div className="rounded-xl border border-[#E2E8E5] bg-white p-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
          <div className="flex items-center justify-between">
            <span className="text-[11px] font-semibold uppercase tracking-wider text-slate-500">
              Devam Eden
            </span>
            <Play className="h-4 w-4 text-sky-600" />
          </div>
          <p className="mt-2 font-mono text-2xl font-bold tabular-nums text-sky-700">
            {kpis.inProgress}
          </p>
        </div>

        <div className="rounded-xl border border-[#E2E8E5] bg-white p-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
          <div className="flex items-center justify-between">
            <span className="text-[11px] font-semibold uppercase tracking-wider text-slate-500">
              Planlanan
            </span>
            <Clock className="h-4 w-4 text-amber-600" />
          </div>
          <p className="mt-2 font-mono text-2xl font-bold tabular-nums text-amber-700">
            {kpis.planned}
          </p>
        </div>

        <div className="rounded-xl border border-[#E2E8E5] bg-white p-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
          <div className="flex items-center justify-between">
            <span className="text-[11px] font-semibold uppercase tracking-wider text-slate-500">
              Tamamlanan
            </span>
            <CheckCircle2 className="h-4 w-4 text-emerald-600" />
          </div>
          <p className="mt-2 font-mono text-2xl font-bold tabular-nums text-emerald-700">
            {kpis.completed}
          </p>
        </div>
      </div>

      {/* Filter Bar */}
      <div className="flex flex-wrap items-center gap-3 rounded-xl border border-[#E2E8E5] bg-white p-3.5 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
        <div className="flex min-w-[180px] flex-1 flex-col gap-1 sm:max-w-[230px]">
          <label htmlFor="wo-filter-machine" className="text-[11px] font-semibold text-slate-500">
            Makine
          </label>
          <select
            id="wo-filter-machine"
            value={selectedMachineId ?? ''}
            onChange={(e) =>
              setSelectedMachineId(e.target.value ? Number(e.target.value) : undefined)
            }
            className="rounded-lg border border-slate-300 bg-white px-2.5 py-1.5 text-xs font-medium text-slate-700 transition focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20 focus:outline-none"
          >
            <option value="">Tüm Makineler</option>
            {machines.map((m) => (
              <option key={m.id} value={m.id}>
                {m.code} — {m.name}
              </option>
            ))}
          </select>
        </div>

        <div className="flex min-w-[150px] flex-1 flex-col gap-1 sm:max-w-[190px]">
          <label htmlFor="wo-filter-status" className="text-[11px] font-semibold text-slate-500">
            Durum
          </label>
          <select
            id="wo-filter-status"
            value={selectedStatus}
            onChange={(e) => setSelectedStatus(e.target.value as WorkOrderStatus | '')}
            className="rounded-lg border border-slate-300 bg-white px-2.5 py-1.5 text-xs font-medium text-slate-700 transition focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20 focus:outline-none"
          >
            <option value="">Tüm Durumlar</option>
            {STATUS_OPTIONS.map((opt) => (
              <option key={opt.value} value={opt.value}>
                {opt.label}
              </option>
            ))}
          </select>
        </div>

        <div className="flex min-w-[150px] flex-1 flex-col gap-1 sm:max-w-[190px]">
          <label htmlFor="wo-filter-shift" className="text-[11px] font-semibold text-slate-500">
            Vardiya
          </label>
          <select
            id="wo-filter-shift"
            value={selectedShiftId ?? ''}
            onChange={(e) =>
              setSelectedShiftId(e.target.value ? Number(e.target.value) : undefined)
            }
            className="rounded-lg border border-slate-300 bg-white px-2.5 py-1.5 text-xs font-medium text-slate-700 transition focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20 focus:outline-none"
          >
            <option value="">Tüm Vardiyalar</option>
            {shifts.map((s) => (
              <option key={s.id} value={s.id}>
                {s.code} — {s.name}
              </option>
            ))}
          </select>
        </div>

        {hasActiveFilters && (
          <div className="flex items-end self-end">
            <button
              type="button"
              onClick={clearFilters}
              className="inline-flex items-center gap-1 rounded-lg border border-[#E2E8E5] bg-white px-2.5 py-1.5 text-xs font-semibold text-slate-600 transition hover:border-red-200 hover:bg-red-50 hover:text-red-700"
            >
              <X className="h-3.5 w-3.5" />
              Temizle
            </button>
          </div>
        )}
      </div>

      {/* Table */}
      <div className="overflow-hidden rounded-xl border border-[#E2E8E5] bg-white shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
        {isLoading ? (
          <div className="flex items-center justify-center gap-2.5 py-16 text-sm text-slate-500">
            <Loader2 className="h-5 w-5 animate-spin text-[#047857]" />
            İş emirleri yükleniyor...
          </div>
        ) : visibleOrders.length === 0 ? (
          <div className="flex flex-col items-center justify-center py-16 text-center">
            <ClipboardList className="h-10 w-10 text-slate-300" />
            <p className="mt-3 text-sm font-semibold text-slate-700">
              Filtreye uygun iş emri bulunamadı
            </p>
            <p className="mt-1 text-xs text-slate-500">
              Filtreleri temizleyebilir veya yeni bir iş emri oluşturabilirsiniz.
            </p>
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full table-auto text-left text-xs">
              <thead>
                <tr className="border-b border-[#E2E8E5] bg-[#F8FAF9] text-[11px] font-semibold uppercase tracking-wider text-slate-500">
                  <th className="px-2.5 py-2.5">İş Emri No</th>
                  <th className="px-2.5 py-2.5">Makine</th>
                  <th className="px-2.5 py-2.5">Ürün</th>
                  <th className="px-2.5 py-2.5">Vardiya</th>
                  <th className="px-2.5 py-2.5 text-right">Hedef / Üretilen / Fire</th>
                  <th className="px-2.5 py-2.5">İlerleme</th>
                  <th className="px-2.5 py-2.5">Planlanan Tarihler</th>
                  <th className="px-2.5 py-2.5">Durum</th>
                  <th className="px-2.5 py-2.5 text-right">Aksiyonlar</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-[#E2E8E5]">
                {visibleOrders.map((wo) => {
                  const badge = STATUS_BADGE_MAP[wo.status];
                  const pct = Math.min(100, Math.max(0, Math.round(wo.completionPercentage)));
                  const isRowBusy = pendingStatusId === wo.id;

                  return (
                    <tr
                      key={wo.id}
                      className="odd:bg-white even:bg-[#EBF2EE] hover:bg-emerald-50/80 transition-colors"
                    >
                      <td className="px-2.5 py-2.5 whitespace-nowrap font-mono font-bold text-slate-900">
                        {wo.orderNumber}
                      </td>

                      <td className="px-2.5 py-2.5">
                        <Link
                          to={`/machines/${wo.machineId}`}
                          className="group inline-flex flex-col text-slate-700 hover:text-[#047857]"
                        >
                          <span className="inline-flex items-center gap-1 whitespace-nowrap font-mono text-[11px] font-bold text-[#047857]">
                            {wo.machineCode}
                            <ExternalLink className="h-3 w-3 opacity-0 transition group-hover:opacity-100" />
                          </span>
                          <span
                            title={wo.machineName}
                            className="max-w-[130px] truncate text-[11px] text-slate-600 group-hover:text-[#065F46]"
                          >
                            {wo.machineName}
                          </span>
                        </Link>
                      </td>

                      <td className="px-2.5 py-2.5">
                        <div
                          title={wo.productName}
                          className="max-w-[160px] truncate font-semibold text-slate-900"
                        >
                          {wo.productName}
                        </div>
                        <div className="font-mono text-[11px] text-slate-500">
                          {wo.productCode}
                        </div>
                      </td>

                      <td className="px-2.5 py-2.5 whitespace-nowrap text-slate-700">
                        {wo.shiftName ?? '—'}
                      </td>

                      <td className="px-2.5 py-2.5 whitespace-nowrap text-right font-mono tabular-nums">
                        <span className="text-slate-700">
                          {wo.targetQuantity.toLocaleString('tr-TR')}
                        </span>
                        <span className="mx-1 text-slate-400">/</span>
                        <span className="font-bold text-emerald-700">
                          {wo.producedQuantity.toLocaleString('tr-TR')}
                        </span>
                        <span className="mx-1 text-slate-400">/</span>
                        <span
                          className={
                            wo.scrapQuantity > 0
                              ? 'font-bold text-red-700'
                              : 'text-slate-400'
                          }
                        >
                          {wo.scrapQuantity.toLocaleString('tr-TR')}
                        </span>
                      </td>

                      <td className="px-2.5 py-2.5">
                        <div className="flex w-24 items-center gap-1.5">
                          <div className="h-2 flex-1 overflow-hidden rounded-full bg-slate-100">
                            <div
                              className={`h-full rounded-full transition-all ${
                                wo.status === 'Cancelled'
                                  ? 'bg-red-400'
                                  : 'bg-[#047857]'
                              }`}
                              style={{ width: `${pct}%` }}
                            />
                          </div>
                          <span className="w-8 text-right font-mono text-[11px] font-semibold tabular-nums text-slate-700">
                            %{pct}
                          </span>
                        </div>
                      </td>

                      <td className="px-2.5 py-2.5 whitespace-nowrap font-mono text-[11px] tabular-nums text-slate-600">
                        <div>{formatDateTimeShort(wo.plannedStartUtc)}</div>
                        <div className="text-slate-400">
                          {formatDateTimeShort(wo.plannedEndUtc)}
                        </div>
                      </td>

                      <td className="px-2.5 py-2.5">
                        <span
                          className={`inline-flex items-center gap-1.5 whitespace-nowrap rounded-full border px-2 py-0.5 text-[11px] font-semibold ${badge.className}`}
                        >
                          <span className={`h-1.5 w-1.5 rounded-full ${badge.dotClassName}`} />
                          {badge.label}
                        </span>
                      </td>

                      <td className="px-2.5 py-2.5">
                        <div className="flex items-center justify-end gap-1">
                          {wo.status === 'Planned' && (
                            <>
                              <button
                                type="button"
                                disabled={isRowBusy}
                                onClick={() =>
                                  statusMutation.mutate({ id: wo.id, status: 'InProgress' })
                                }
                                className="inline-flex items-center gap-1 whitespace-nowrap rounded-md border border-[#A7F3D0] bg-[#ECFDF5] px-2 py-1 text-[11px] font-semibold text-[#065F46] transition hover:bg-emerald-100 disabled:opacity-50"
                              >
                                <Play className="h-3 w-3" />
                                Başlat
                              </button>
                              <button
                                type="button"
                                disabled={isRowBusy}
                                onClick={() =>
                                  statusMutation.mutate({ id: wo.id, status: 'Cancelled' })
                                }
                                className="inline-flex items-center gap-1 whitespace-nowrap rounded-md border border-red-200 bg-red-50 px-2 py-1 text-[11px] font-semibold text-red-700 transition hover:bg-red-100 disabled:opacity-50"
                              >
                                <XCircle className="h-3 w-3" />
                                İptal
                              </button>
                            </>
                          )}

                          {wo.status === 'InProgress' && (
                            <>
                              <button
                                type="button"
                                disabled={isRowBusy}
                                onClick={() =>
                                  statusMutation.mutate({ id: wo.id, status: 'Completed' })
                                }
                                className="inline-flex items-center gap-1 whitespace-nowrap rounded-md border border-[#A7F3D0] bg-[#ECFDF5] px-2 py-1 text-[11px] font-semibold text-[#065F46] transition hover:bg-emerald-100 disabled:opacity-50"
                              >
                                <CheckCircle2 className="h-3 w-3" />
                                Tamamla
                              </button>
                              <button
                                type="button"
                                disabled={isRowBusy}
                                onClick={() =>
                                  statusMutation.mutate({ id: wo.id, status: 'Cancelled' })
                                }
                                className="inline-flex items-center gap-1 whitespace-nowrap rounded-md border border-red-200 bg-red-50 px-2 py-1 text-[11px] font-semibold text-red-700 transition hover:bg-red-100 disabled:opacity-50"
                              >
                                <XCircle className="h-3 w-3" />
                                İptal
                              </button>
                            </>
                          )}

                          {canManageWorkOrders && (
                            <button
                              type="button"
                              onClick={() => setDeletingOrder(wo)}
                              title="İş Emrini Sil"
                              className="rounded-md border border-[#E2E8E5] bg-white px-2 py-1 whitespace-nowrap text-slate-500 transition hover:border-red-200 hover:bg-red-50 hover:text-red-700"
                            >
                              <Trash2 className="h-3.5 w-3.5" />
                            </button>
                          )}
                        </div>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}
      </div>

      {/* Create Work Order Modal */}
      {isCreateOpen && canManageWorkOrders && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/45 p-4 backdrop-blur-xs">
          <div className="w-full max-w-lg overflow-hidden rounded-xl border border-[#E2E8E5] bg-white shadow-[0_20px_50px_-12px_rgba(15,23,42,0.22)]">
            <div className="flex items-center justify-between border-b border-[#E2E8E5] px-5 py-4">
              <div>
                <h2 className="text-base font-bold text-slate-900">Yeni İş Emri Oluştur</h2>
                <p className="mt-0.5 text-xs text-slate-500">
                  Planlanan üretim hedeflerini ve zaman penceresini tanımlayın.
                </p>
              </div>
              <button
                type="button"
                onClick={() => setIsCreateOpen(false)}
                className="rounded-lg p-1.5 text-slate-400 transition hover:bg-slate-100 hover:text-slate-700"
              >
                <X className="h-4 w-4" />
              </button>
            </div>

            <form onSubmit={handleCreateSubmit} className="space-y-4 p-5">
              {formError && (
                <div className="rounded-lg border border-red-200 bg-red-50 px-3 py-2 text-xs font-medium text-red-700">
                  {formError}
                </div>
              )}

              <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
                <div>
                  <label className="mb-1 block text-xs font-semibold text-slate-700">
                    İş Emri No *
                  </label>
                  <input
                    type="text"
                    required
                    value={orderNumber}
                    onChange={(e) => setOrderNumber(e.target.value)}
                    placeholder="WO-2026-001"
                    className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 font-mono text-xs text-slate-900 outline-none focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20"
                  />
                </div>

                <div>
                  <label className="mb-1 block text-xs font-semibold text-slate-700">
                    Hedef Miktar *
                  </label>
                  <input
                    type="number"
                    min={1}
                    step={1}
                    required
                    value={targetQuantity}
                    onChange={(e) => setTargetQuantity(e.target.value)}
                    className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 font-mono text-xs tabular-nums text-slate-900 outline-none focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20"
                  />
                </div>
              </div>

              <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
                <div>
                  <label className="mb-1 block text-xs font-semibold text-slate-700">
                    Makine *
                  </label>
                  <select
                    required
                    value={machineId}
                    onChange={(e) => setMachineId(e.target.value)}
                    className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-xs text-slate-900 outline-none focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20"
                  >
                    <option value="">Makine seçin...</option>
                    {machines.map((m) => (
                      <option key={m.id} value={m.id}>
                        {m.code} — {m.name}
                      </option>
                    ))}
                  </select>
                </div>

                <div>
                  <label className="mb-1 block text-xs font-semibold text-slate-700">
                    Vardiya (Opsiyonel)
                  </label>
                  <select
                    value={shiftId}
                    onChange={(e) => setShiftId(e.target.value)}
                    className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-xs text-slate-900 outline-none focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20"
                  >
                    <option value="">Vardiya seçilmedi</option>
                    {shifts.map((s) => (
                      <option key={s.id} value={s.id}>
                        {s.code} — {s.name}
                      </option>
                    ))}
                  </select>
                </div>
              </div>

              <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
                <div>
                  <label className="mb-1 block text-xs font-semibold text-slate-700">
                    Ürün Kodu *
                  </label>
                  <input
                    type="text"
                    required
                    value={productCode}
                    onChange={(e) => setProductCode(e.target.value)}
                    placeholder="PRD-AX100"
                    className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 font-mono text-xs text-slate-900 outline-none focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20"
                  />
                </div>

                <div>
                  <label className="mb-1 block text-xs font-semibold text-slate-700">
                    Ürün Adı *
                  </label>
                  <input
                    type="text"
                    required
                    value={productName}
                    onChange={(e) => setProductName(e.target.value)}
                    placeholder="Alüminyum Gövde Kapak"
                    className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-xs text-slate-900 outline-none focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20"
                  />
                </div>
              </div>

              <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
                <div>
                  <label className="mb-1 block text-xs font-semibold text-slate-700">
                    Planlanan Başlangıç *
                  </label>
                  <input
                    type="datetime-local"
                    required
                    value={plannedStartLocal}
                    onChange={(e) => setPlannedStartLocal(e.target.value)}
                    className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 font-mono text-xs text-slate-900 outline-none focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20"
                  />
                </div>

                <div>
                  <label className="mb-1 block text-xs font-semibold text-slate-700">
                    Planlanan Bitiş *
                  </label>
                  <input
                    type="datetime-local"
                    required
                    value={plannedEndLocal}
                    onChange={(e) => setPlannedEndLocal(e.target.value)}
                    className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 font-mono text-xs text-slate-900 outline-none focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20"
                  />
                </div>
              </div>

              <div className="flex items-center justify-end gap-2.5 border-t border-[#E2E8E5] pt-4">
                <button
                  type="button"
                  onClick={() => setIsCreateOpen(false)}
                  className="rounded-lg border border-[#E2E8E5] bg-white px-3.5 py-2 text-xs font-semibold text-slate-700 transition hover:bg-slate-50"
                >
                  Vazgeç
                </button>
                <button
                  type="submit"
                  disabled={createMutation.isPending}
                  className="inline-flex items-center gap-1.5 rounded-lg bg-[#047857] px-4 py-2 text-xs font-semibold text-white shadow-xs transition hover:bg-[#065F46] disabled:opacity-60"
                >
                  {createMutation.isPending && <Loader2 className="h-3.5 w-3.5 animate-spin" />}
                  İş Emri Oluştur
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Delete Confirmation Modal */}
      {deletingOrder && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/45 p-4 backdrop-blur-xs">
          <div className="w-full max-w-md rounded-xl border border-[#E2E8E5] bg-white p-5 shadow-[0_20px_50px_-12px_rgba(15,23,42,0.22)]">
            <h3 className="text-base font-bold text-slate-900">İş Emrini Sil</h3>
            <p className="mt-2 text-xs leading-relaxed text-slate-600">
              <span className="font-mono font-bold text-red-700">
                {deletingOrder.orderNumber}
              </span>{' '}
              ({deletingOrder.productName}) iş emrini kalıcı olarak silmek istediğinize emin misiniz?
            </p>
            <div className="mt-5 flex items-center justify-end gap-2.5">
              <button
                type="button"
                onClick={() => setDeletingOrder(null)}
                className="rounded-lg border border-[#E2E8E5] bg-white px-3.5 py-2 text-xs font-semibold text-slate-700 transition hover:bg-slate-50"
              >
                Vazgeç
              </button>
              <button
                type="button"
                disabled={deleteMutation.isPending}
                onClick={() => deleteMutation.mutate(deletingOrder.id)}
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
