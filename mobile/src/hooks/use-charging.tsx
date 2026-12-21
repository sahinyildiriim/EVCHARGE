import { createContext, use, useEffect, useState, type ReactNode } from 'react';
import { AppState } from 'react-native';

import { useAuth } from '@/hooks/use-auth';
import { useNow } from '@/hooks/use-now';
import { get, post, query } from '@/lib/api/client';
import type { SessionDto, StartSessionRequest } from '@/lib/api/types';

/** How often the active session is read again while the app is open. */
const POLL_MS = 10_000;

type ChargingContextValue = {
  /** The session charging now, or null. */
  active: SessionDto | null;
  start: (request: StartSessionRequest) => Promise<SessionDto>;
  /** Stops charging; the session then awaits payment (or is paid when nothing was used). */
  stop: (id: number) => Promise<SessionDto>;
  /** Pays a stopped session with the given card (the default one if left out). */
  pay: (id: number, cardId?: number) => Promise<SessionDto>;
  refresh: () => Promise<void>;
};

const ChargingContext = createContext<ChargingContextValue | null>(null);

const fetchActive = async () => (await get<SessionDto | undefined>('/api/sessions/active')) ?? null;

/**
 * Keeps track of the driver's running session, so every screen can show it. The server may stop
 * a session on its own (battery full, the booking over), so it is read again regularly.
 */
export function ChargingProvider({ children }: { children: ReactNode }) {
  const userId = useAuth().user?.id ?? null;
  const [state, setState] = useState<{ userId: string | null; active: SessionDto | null }>({
    userId: null,
    active: null,
  });
  const active = state.userId === userId ? state.active : null;

  const update = (session: SessionDto | null) => setState({ userId, active: session });

  useEffect(() => {
    if (!userId) return;
    let alive = true;
    const read = () =>
      fetchActive().then(
        (session) => alive && setState({ userId, active: session }),
        () => {
          // Offline for a moment: keep showing the last known state.
        },
      );
    read();
    const timer = setInterval(read, POLL_MS);
    const subscription = AppState.addEventListener('change', (next) => next === 'active' && read());
    return () => {
      alive = false;
      clearInterval(timer);
      subscription.remove();
    };
  }, [userId]);

  const value: ChargingContextValue = {
    active,
    start: async (request) => {
      const session = await post<SessionDto>('/api/sessions', request);
      update(session);
      return session;
    },
    stop: async (id) => {
      const session = await post<SessionDto>(`/api/sessions/${id}/stop`);
      update(null);
      return session;
    },
    pay: (id, cardId) => post<SessionDto>(`/api/sessions/${id}/pay`, { cardId: cardId ?? null }),
    refresh: async () => update(await fetchActive()),
  };

  return <ChargingContext value={value}>{children}</ChargingContext>;
}

export function useCharging() {
  const context = use(ChargingContext);
  if (!context) throw new Error('useCharging must be used inside ChargingProvider');
  return context;
}

/**
 * Energy and cost of a running session, counted up every second between server reads: the
 * server simulates charging at a steady power until the battery is full.
 */
export function useLiveSession(session: SessionDto | null) {
  const now = useNow(1000);
  if (!session || session.status !== 'active') {
    return {
      energyKwh: session?.energyKwh ?? 0,
      amount: session?.amount ?? 0,
      elapsedMs: session?.endedAt ? Date.parse(session.endedAt) - Date.parse(session.startedAt) : 0,
    };
  }
  const started = Date.parse(session.startedAt);
  const elapsedMs = Math.max(0, now - started);
  const fullAt = session.estimatedFullAt ? Date.parse(session.estimatedFullAt) : null;
  const chargingMs = fullAt === null ? elapsedMs : Math.min(elapsedMs, Math.max(0, fullAt - started));
  const energyKwh = Math.max(session.energyKwh, (session.powerKw * chargingMs) / 3_600_000);
  return {
    energyKwh,
    amount: Math.round(energyKwh * session.pricePerKwh * 100) / 100,
    elapsedMs,
  };
}

/** The driver's sessions, newest first. */
export const fetchSessions = (page = 1, pageSize = 50) =>
  get<SessionDto[]>(`/api/sessions${query({ page, pageSize })}`);
