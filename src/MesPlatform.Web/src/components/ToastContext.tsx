import {
  createContext,
  useCallback,
  useContext,
  useMemo,
  useRef,
  useState,
  type ReactNode,
} from 'react';
import {
  AlertOctagon,
  AlertTriangle,
  CheckCircle2,
  Info,
  X,
} from 'lucide-react';

export type ToastVariant = 'critical' | 'warning' | 'success' | 'info';

export interface ToastInput {
  variant: ToastVariant;
  title: string;
  message?: string;
  durationMs?: number;
}

interface ToastItem extends ToastInput {
  id: string;
  createdAt: number;
}

interface ToastContextValue {
  addToast: (toast: ToastInput) => void;
  dismissToast: (id: string) => void;
}

const ToastContext = createContext<ToastContextValue | null>(null);

const MAX_TOASTS = 5;

const VARIANT_STYLES: Record<
  ToastVariant,
  { accentBar: string; iconBg: string; title: string }
> = {
  critical: {
    accentBar: 'bg-[#DC2626]',
    iconBg: 'border-red-200 bg-red-50 text-red-700',
    title: 'text-slate-900',
  },
  warning: {
    accentBar: 'bg-[#D97706]',
    iconBg: 'border-amber-200 bg-amber-50 text-amber-700',
    title: 'text-slate-900',
  },
  success: {
    accentBar: 'bg-[#059669]',
    iconBg: 'border-emerald-200 bg-emerald-50 text-emerald-700',
    title: 'text-slate-900',
  },
  info: {
    accentBar: 'bg-[#0284C7]',
    iconBg: 'border-sky-200 bg-sky-50 text-sky-700',
    title: 'text-slate-900',
  },
};

function ToastIcon({ variant }: { variant: ToastVariant }) {
  switch (variant) {
    case 'critical':
      return <AlertOctagon className="h-4 w-4" />;
    case 'warning':
      return <AlertTriangle className="h-4 w-4" />;
    case 'success':
      return <CheckCircle2 className="h-4 w-4" />;
    case 'info':
      return <Info className="h-4 w-4" />;
  }
}

export function ToastProvider({ children }: { children: ReactNode }) {
  const [toasts, setToasts] = useState<ToastItem[]>([]);
  const timersRef = useRef<Map<string, number>>(new Map());

  const dismissToast = useCallback((id: string) => {
    const timer = timersRef.current.get(id);
    if (timer !== undefined) {
      window.clearTimeout(timer);
      timersRef.current.delete(id);
    }
    setToasts((prev) => prev.filter((t) => t.id !== id));
  }, []);

  const addToast = useCallback(
    (input: ToastInput) => {
      const id = `${Date.now()}-${Math.random().toString(36).slice(2, 8)}`;
      const defaultDuration = input.variant === 'critical' ? 9000 : 5500;
      const durationMs = input.durationMs ?? defaultDuration;

      setToasts((prev) => {
        const next = [{ ...input, id, createdAt: Date.now() }, ...prev];
        return next.slice(0, MAX_TOASTS);
      });

      if (durationMs > 0) {
        const timer = window.setTimeout(() => {
          dismissToast(id);
        }, durationMs);
        timersRef.current.set(id, timer);
      }
    },
    [dismissToast],
  );

  const value = useMemo(
    () => ({ addToast, dismissToast }),
    [addToast, dismissToast],
  );

  return (
    <ToastContext.Provider value={value}>
      {children}
      <div
        aria-live="polite"
        className="pointer-events-none fixed right-4 bottom-4 z-50 flex w-full max-w-sm flex-col gap-2.5"
      >
        {toasts.map((toast) => {
          const style = VARIANT_STYLES[toast.variant];
          return (
            <div
              key={toast.id}
              className="pointer-events-auto relative flex items-start gap-3 overflow-hidden rounded-xl border border-[#E2E8E5] bg-white p-3.5 pl-4.5 shadow-[0_12px_28px_-6px_rgba(15,23,42,0.12),0_4px_10px_-4px_rgba(15,23,42,0.06)] transition-all"
            >
              <span
                aria-hidden="true"
                className={`absolute top-0 bottom-0 left-0 w-1 ${style.accentBar}`}
              />
              <div className={`mt-0.5 rounded-lg border p-1.5 ${style.iconBg}`}>
                <ToastIcon variant={toast.variant} />
              </div>
              <div className="min-w-0 flex-1">
                <p className={`text-sm font-semibold leading-tight ${style.title}`}>
                  {toast.title}
                </p>
                {toast.message && (
                  <p className="mt-1 text-xs leading-relaxed text-slate-600">
                    {toast.message}
                  </p>
                )}
              </div>
              <button
                type="button"
                onClick={() => dismissToast(toast.id)}
                className="rounded-md p-1 text-slate-400 transition hover:bg-slate-100 hover:text-slate-700"
                aria-label="Bildirimi kapat"
              >
                <X className="h-3.5 w-3.5" />
              </button>
            </div>
          );
        })}
      </div>
    </ToastContext.Provider>
  );
}

export function useToast(): ToastContextValue {
  const ctx = useContext(ToastContext);
  if (!ctx) {
    throw new Error('useToast must be used within a ToastProvider');
  }
  return ctx;
}
