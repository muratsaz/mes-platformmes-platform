import { useEffect, useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CheckCircle2, Clock, Loader2, Tag, X } from 'lucide-react';
import { downtimeReasonsApi, downtimesApi } from '../api/endpoints';
import { useToast } from './ToastContext';
import type { DowntimeEventDto } from '../types/mes';

interface AssignDowntimeReasonModalProps {
  downtime: DowntimeEventDto | null;
  onClose: () => void;
}

export function AssignDowntimeReasonModal({
  downtime,
  onClose,
}: AssignDowntimeReasonModalProps) {
  const queryClient = useQueryClient();
  const { addToast } = useToast();

  const [selectedReasonId, setSelectedReasonId] = useState<number | ''>('');
  const [notes, setNotes] = useState('');

  const { data: reasons = [], isLoading: reasonsLoading } = useQuery({
    queryKey: ['downtime-reasons'],
    queryFn: downtimeReasonsApi.getAll,
    enabled: Boolean(downtime),
    staleTime: 60000,
  });

  useEffect(() => {
    if (downtime) {
      setSelectedReasonId(downtime.downtimeReasonId ?? '');
      setNotes(downtime.notes ?? '');
    }
  }, [downtime]);

  const groupedReasons = useMemo(() => {
    const active = reasons.filter(
      (r) => r.isActive || r.id === downtime?.downtimeReasonId,
    );
    const unplanned = active.filter((r) => !r.isPlanned);
    const planned = active.filter((r) => r.isPlanned);
    return { unplanned, planned };
  }, [reasons, downtime?.downtimeReasonId]);

  const mutation = useMutation({
    mutationFn: (payload: { id: number; downtimeReasonId: number; notes: string | null }) =>
      downtimesApi.assignReason(payload.id, {
        downtimeReasonId: payload.downtimeReasonId,
        notes: payload.notes,
      }),
    onSuccess: (updated) => {
      void queryClient.invalidateQueries({ queryKey: ['downtimes'] });
      void queryClient.invalidateQueries({ queryKey: ['dashboard', 'summary'] });
      addToast({
        variant: 'success',
        title: 'Duruş Nedeni Kaydedildi',
        message: `${updated.machineCode} — ${updated.downtimeReasonName ?? 'Neden atandı'}`,
      });
      onClose();
    },
    onError: () => {
      addToast({
        variant: 'critical',
        title: 'Atama Başarısız',
        message: 'Duruş nedeni kaydedilirken bir hata oluştu.',
      });
    },
  });

  if (!downtime) return null;

  const selectedReasonObj = reasons.find((r) => r.id === selectedReasonId);

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    if (typeof selectedReasonId !== 'number') return;
    mutation.mutate({
      id: downtime.id,
      downtimeReasonId: selectedReasonId,
      notes: notes.trim() ? notes.trim() : null,
    });
  };

  return (
    <div
      className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/45 p-4 backdrop-blur-xs"
      role="dialog"
      aria-modal="true"
      aria-labelledby="assign-downtime-modal-title"
    >
      <div className="w-full max-w-lg overflow-hidden rounded-xl border border-[#E2E8E5] bg-white shadow-[0_20px_50px_-12px_rgba(15,23,42,0.22)]">
        {/* Header */}
        <div className="flex items-center justify-between border-b border-[#E2E8E5] bg-white px-5 py-4">
          <div className="flex items-center gap-3">
            <div className="flex h-9 w-9 items-center justify-center rounded-lg border border-amber-200 bg-amber-50 text-amber-700">
              <Tag className="h-4 w-4" />
            </div>
            <div>
              <h2
                id="assign-downtime-modal-title"
                className="text-sm font-bold text-slate-900"
              >
                Duruş Nedeni Ata
              </h2>
              <p className="mt-0.5 flex items-center gap-1.5 text-xs text-slate-600">
                <span className="rounded border border-[#A7F3D0] bg-[#ECFDF5] px-1.5 py-0.5 font-mono text-[11px] font-semibold text-[#065F46]">
                  {downtime.machineCode}
                </span>
                <span className="truncate">{downtime.machineName}</span>
              </p>
            </div>
          </div>
          <button
            type="button"
            onClick={onClose}
            className="rounded-lg p-1.5 text-slate-400 transition hover:bg-slate-100 hover:text-slate-700"
            aria-label="Kapat"
          >
            <X className="h-4 w-4" />
          </button>
        </div>

        {/* Body */}
        <form onSubmit={handleSubmit} className="space-y-4 p-5">
          {/* Downtime summary strip */}
          <div className="grid grid-cols-2 gap-3 rounded-lg border border-[#E2E8E5] bg-[#F4F7F5] p-3 text-xs">
            <div>
              <div className="text-[11px] font-medium text-slate-500">Başlangıç</div>
              <div className="font-mono tabular-nums mt-0.5 font-semibold text-slate-900">
                {new Date(downtime.startedAtUtc).toLocaleString('tr-TR')}
              </div>
            </div>
            <div>
              <div className="text-[11px] font-medium text-slate-500">Durum</div>
              <div className="mt-0.5 flex items-center gap-1.5">
                {downtime.isOpen ? (
                  <span className="inline-flex items-center gap-1.5 rounded-full border border-red-200 bg-red-50 px-2 py-0.5 text-[11px] font-semibold text-red-700">
                    <span className="h-1.5 w-1.5 rounded-full bg-[#DC2626] animate-pulse" />
                    Devam Ediyor
                  </span>
                ) : (
                  <span className="inline-flex items-center gap-1 rounded-full border border-[#E2E8E5] bg-white px-2 py-0.5 text-[11px] font-medium text-slate-700">
                    <Clock className="h-3 w-3 text-slate-500" />
                    Kapalı
                  </span>
                )}
              </div>
            </div>
          </div>

          {/* Reason Select */}
          <div>
            <label
              htmlFor="downtime-reason-select"
              className="mb-1.5 block text-xs font-semibold uppercase tracking-wider text-slate-600"
            >
              Duruş Nedeni <span className="text-red-600">*</span>
            </label>
            {reasonsLoading ? (
              <div className="flex h-10 items-center gap-2 rounded-lg border border-[#E2E8E5] bg-[#F4F7F5] px-3 text-xs text-slate-500">
                <Loader2 className="h-3.5 w-3.5 animate-spin text-[#047857]" />
                Nedenler yükleniyor...
              </div>
            ) : (
              <select
                id="downtime-reason-select"
                required
                value={selectedReasonId}
                onChange={(e) =>
                  setSelectedReasonId(e.target.value ? Number(e.target.value) : '')
                }
                className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-xs text-slate-900 transition focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20 focus:outline-none"
              >
                <option value="">Bir duruş nedeni seçin...</option>
                {groupedReasons.unplanned.length > 0 && (
                  <optgroup label="Plansız Duruşlar">
                    {groupedReasons.unplanned.map((reason) => (
                      <option key={reason.id} value={reason.id}>
                        [{reason.code}] {reason.name} — {reason.category} (Plansız)
                      </option>
                    ))}
                  </optgroup>
                )}
                {groupedReasons.planned.length > 0 && (
                  <optgroup label="Planlı Duruşlar">
                    {groupedReasons.planned.map((reason) => (
                      <option key={reason.id} value={reason.id}>
                        [{reason.code}] {reason.name} — {reason.category} (Planlı)
                      </option>
                    ))}
                  </optgroup>
                )}
              </select>
            )}

            {selectedReasonObj && (
              <div className="mt-2 flex items-center gap-2 text-[11px]">
                <span
                  className={`rounded-md border px-2 py-0.5 font-semibold ${
                    selectedReasonObj.isPlanned
                      ? 'border-sky-200 bg-sky-50 text-sky-700'
                      : 'border-red-200 bg-red-50 text-red-700'
                  }`}
                >
                  {selectedReasonObj.isPlanned ? 'Planlı Duruş' : 'Plansız Duruş'}
                </span>
                <span className="text-slate-500">
                  Kategori:{' '}
                  <span className="font-medium text-slate-700">
                    {selectedReasonObj.category}
                  </span>
                </span>
              </div>
            )}
          </div>

          {/* Notes */}
          <div>
            <div className="mb-1.5 flex items-center justify-between">
              <label
                htmlFor="downtime-notes-input"
                className="text-xs font-semibold uppercase tracking-wider text-slate-600"
              >
                Operatör Notu (Opsiyonel)
              </label>
              <span className="font-mono tabular-nums text-[11px] text-slate-500">
                {notes.length} / 1000
              </span>
            </div>
            <textarea
              id="downtime-notes-input"
              rows={3}
              maxLength={1000}
              value={notes}
              onChange={(e) => setNotes(e.target.value)}
              placeholder="Arıza detayı, yapılan müdahale veya açıklama girin..."
              className="w-full resize-none rounded-lg border border-slate-300 bg-white px-3 py-2 text-xs text-slate-900 placeholder-slate-400 transition focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20 focus:outline-none"
            />
          </div>

          {/* Footer Buttons */}
          <div className="flex items-center justify-end gap-2.5 border-t border-[#E2E8E5] pt-4">
            <button
              type="button"
              onClick={onClose}
              disabled={mutation.isPending}
              className="rounded-lg border border-[#E2E8E5] bg-white px-3.5 py-2 text-xs font-semibold text-slate-700 transition hover:bg-slate-50 disabled:opacity-50"
            >
              İptal
            </button>
            <button
              type="submit"
              disabled={mutation.isPending || typeof selectedReasonId !== 'number'}
              className="inline-flex items-center gap-1.5 rounded-lg bg-[#047857] px-4 py-2 text-xs font-semibold text-white shadow-xs transition hover:bg-[#065F46] disabled:cursor-not-allowed disabled:opacity-50"
            >
              {mutation.isPending ? (
                <Loader2 className="h-3.5 w-3.5 animate-spin" />
              ) : (
                <CheckCircle2 className="h-3.5 w-3.5" />
              )}
              <span>Kaydet</span>
            </button>
          </div>
        </form>
      </div>
    </div>
  );
}
