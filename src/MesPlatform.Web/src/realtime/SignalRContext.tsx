import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useRef,
  useState,
  type ReactNode,
} from 'react';
import * as signalR from '@microsoft/signalr';
import { useQueryClient } from '@tanstack/react-query';
import { useAuth } from '../auth/AuthContext';
import { tokenStorage } from '../auth/tokenStorage';
import { useToast } from '../components/ToastContext';
import type {
  AlertDto,
  DowntimeEventDto,
  MachineLiveStateDto,
  MachineStatusChangedPayload,
  TelemetryPointDto,
} from '../types/mes';

export type SignalRConnectionState = 'Connected' | 'Reconnecting' | 'Disconnected';

interface SignalRContextValue {
  connectionState: SignalRConnectionState;
  lastEventAt: string | null;
  joinMachineGroup: (machineId: number) => Promise<void>;
  leaveMachineGroup: (machineId: number) => Promise<void>;
}

const SignalRContext = createContext<SignalRContextValue | null>(null);

const API_BASE_URL = (import.meta.env.VITE_API_BASE_URL as string | undefined) || '';
const RECONNECT_DELAYS_MS = [0, 2000, 5000, 10000, 30000];
const MAX_HISTORY_CACHE_POINTS = 200;

export function SignalRProvider({ children }: { children: ReactNode }) {
  const { isAuthenticated } = useAuth();
  const queryClient = useQueryClient();
  const { addToast } = useToast();

  const [connectionState, setConnectionState] =
    useState<SignalRConnectionState>('Disconnected');
  const [lastEventAt, setLastEventAt] = useState<string | null>(null);

  const connectionRef = useRef<signalR.HubConnection | null>(null);

  useEffect(() => {
    if (!isAuthenticated) {
      if (connectionRef.current) {
        void connectionRef.current.stop();
        connectionRef.current = null;
      }
      setConnectionState('Disconnected');
      return;
    }

    const hubUrl = `${API_BASE_URL}/hubs/factory`;
    const connection = new signalR.HubConnectionBuilder()
      .withUrl(hubUrl, {
        accessTokenFactory: () => tokenStorage.getAccessToken() ?? '',
      })
      .withAutomaticReconnect(RECONNECT_DELAYS_MS)
      .configureLogging(signalR.LogLevel.Warning)
      .build();

    connectionRef.current = connection;

    connection.onreconnecting(() => {
      setConnectionState('Reconnecting');
    });

    connection.onreconnected(() => {
      setConnectionState('Connected');
      void queryClient.invalidateQueries({ queryKey: ['telemetry', 'live'] });
      void queryClient.invalidateQueries({ queryKey: ['dashboard', 'summary'] });
    });

    connection.onclose(() => {
      setConnectionState('Disconnected');
    });

    // 1. TelemetryReceived -> update live cache in-place + append to history cache if mounted
    connection.on('TelemetryReceived', (state: MachineLiveStateDto) => {
      setLastEventAt(new Date().toISOString());

      queryClient.setQueriesData<MachineLiveStateDto[]>(
        { queryKey: ['telemetry', 'live'] },
        (existing) => {
          if (!existing) return existing;
          const idx = existing.findIndex((m) => m.machineId === state.machineId);
          if (idx === -1) {
            return existing;
          }
          const updated = existing.slice();
          updated[idx] = state;
          return updated;
        },
      );

      queryClient.setQueriesData<TelemetryPointDto[]>(
        { queryKey: ['telemetry', 'history', state.machineId] },
        (existing) => {
          if (!existing) return existing;
          const syntheticPoint: TelemetryPointDto = {
            id: Date.now(),
            machineId: state.machineId,
            workOrderId: state.activeWorkOrderId,
            timestamp: state.lastUpdatedUtc,
            status: state.status,
            speed: state.speed,
            temperature: state.temperature,
            goodCountDelta: 0,
            scrapCountDelta: 0,
          };
          const next = [...existing, syntheticPoint];
          return next.length > MAX_HISTORY_CACHE_POINTS
            ? next.slice(next.length - MAX_HISTORY_CACHE_POINTS)
            : next;
        },
      );
    });

    // 2. MachineStatusChanged -> update status in live cache + refresh summary
    connection.on('MachineStatusChanged', (payload: MachineStatusChangedPayload) => {
      setLastEventAt(new Date().toISOString());

      queryClient.setQueriesData<MachineLiveStateDto[]>(
        { queryKey: ['telemetry', 'live'] },
        (existing) => {
          if (!existing) return existing;
          return existing.map((item) =>
            item.machineId === payload.machineId
              ? {
                  ...item,
                  status: payload.newStatus,
                  lastUpdatedUtc: payload.changedAtUtc,
                }
              : item,
          );
        },
      );

      void queryClient.invalidateQueries({ queryKey: ['dashboard', 'summary'] });
    });

    // 3. AlertCreated -> prepend to alerts cache, invalidate summary, show SCADA toast
    connection.on('AlertCreated', (alert: AlertDto) => {
      setLastEventAt(new Date().toISOString());

      queryClient.setQueriesData<AlertDto[]>({ queryKey: ['alerts'] }, (existing) => {
        if (!existing) return existing;
        if (existing.some((a) => a.id === alert.id)) return existing;
        return [alert, ...existing];
      });

      void queryClient.invalidateQueries({ queryKey: ['alerts'] });
      void queryClient.invalidateQueries({ queryKey: ['dashboard', 'summary'] });

      const variant =
        alert.severity === 'Critical'
          ? 'critical'
          : alert.severity === 'Warning'
            ? 'warning'
            : 'info';

      addToast({
        variant,
        title: `[${alert.machineCode}] ${alert.title}`,
        message: alert.message,
      });
    });

    // 4. AlertUpdated -> update alerts cache + summary
    connection.on('AlertUpdated', (alert: AlertDto) => {
      setLastEventAt(new Date().toISOString());

      queryClient.setQueriesData<AlertDto[]>({ queryKey: ['alerts'] }, (existing) => {
        if (!existing) return existing;
        return existing.map((item) => (item.id === alert.id ? alert : item));
      });

      void queryClient.invalidateQueries({ queryKey: ['alerts'] });
      void queryClient.invalidateQueries({ queryKey: ['dashboard', 'summary'] });
    });

    // 5. DowntimeUpdated -> invalidate downtimes + summary
    connection.on('DowntimeUpdated', (_dt: DowntimeEventDto) => {
      setLastEventAt(new Date().toISOString());
      void queryClient.invalidateQueries({ queryKey: ['downtimes'] });
      void queryClient.invalidateQueries({ queryKey: ['dashboard', 'summary'] });
    });

    let cancelled = false;
    setConnectionState('Reconnecting');

    connection
      .start()
      .then(() => {
        if (!cancelled) {
          setConnectionState('Connected');
        }
      })
      .catch(() => {
        if (!cancelled) {
          setConnectionState('Disconnected');
        }
      });

    return () => {
      cancelled = true;
      void connection.stop();
      if (connectionRef.current === connection) {
        connectionRef.current = null;
      }
    };
  }, [isAuthenticated, queryClient, addToast]);

  const joinMachineGroup = useCallback(async (machineId: number) => {
    const conn = connectionRef.current;
    if (conn && conn.state === signalR.HubConnectionState.Connected) {
      try {
        await conn.invoke('JoinMachineGroup', machineId);
      } catch {
        // Ignore if operator is restricted or connection is transitioning
      }
    }
  }, []);

  const leaveMachineGroup = useCallback(async (machineId: number) => {
    const conn = connectionRef.current;
    if (conn && conn.state === signalR.HubConnectionState.Connected) {
      try {
        await conn.invoke('LeaveMachineGroup', machineId);
      } catch {
        // Ignore cleanup errors
      }
    }
  }, []);

  const value = useMemo<SignalRContextValue>(
    () => ({
      connectionState,
      lastEventAt,
      joinMachineGroup,
      leaveMachineGroup,
    }),
    [connectionState, lastEventAt, joinMachineGroup, leaveMachineGroup],
  );

  return <SignalRContext.Provider value={value}>{children}</SignalRContext.Provider>;
}

export function useSignalR(): SignalRContextValue {
  const ctx = useContext(SignalRContext);
  if (!ctx) {
    throw new Error('useSignalR must be used within a SignalRProvider');
  }
  return ctx;
}
