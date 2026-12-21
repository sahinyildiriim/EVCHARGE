import { createContext, use, type ReactNode } from 'react';

import type { Socket } from '@/constants/stations';
import { useAuth } from '@/hooks/use-auth';
import { useResource } from '@/hooks/use-resource';
import { get, post, query } from '@/lib/api/client';
import type {
  AppointmentDto,
  AppointmentStatus,
  CancelAppointmentResult,
  CreateAppointmentRequest,
} from '@/lib/api/types';

export type Appointment = {
  id: number;
  stationId: number;
  stationName: string;
  connectorId: number;
  vehicleId: number | null;
  vehicleName: string;
  socket: Socket;
  powerKw: number;
  /** Start time, in ms since the epoch. */
  start: number;
  /** Booked length, in minutes. */
  duration: number;
  status: AppointmentStatus;
  reservationFee: number;
  refundableIfCancelled: boolean;
};

const toAppointment = (dto: AppointmentDto): Appointment => {
  const start = Date.parse(dto.startsAt);
  return {
    id: dto.id,
    stationId: dto.stationId,
    stationName: dto.stationName,
    connectorId: dto.connectorId,
    vehicleId: dto.vehicleId,
    vehicleName: dto.vehicleName,
    socket: dto.connectorType,
    powerKw: dto.connectorPowerKw,
    start,
    duration: Math.round((Date.parse(dto.endsAt) - start) / 60_000),
    status: dto.status,
    reservationFee: dto.reservationFee,
    refundableIfCancelled: dto.refundableIfCancelled,
  };
};

type AppointmentsContextValue = {
  /** Upcoming ones soonest first, then past ones newest first. */
  appointments: Appointment[];
  loading: boolean;
  error: string | null;
  reload: () => Promise<void>;
  addAppointment: (request: CreateAppointmentRequest) => Promise<Appointment>;
  /** Resolves to whether the reservation fee was refunded. */
  cancelAppointment: (id: number) => Promise<boolean>;
};

const AppointmentsContext = createContext<AppointmentsContextValue | null>(null);

/** Booking:EarlyStartMinutes and Booking:NoShowGraceMinutes on the server. */
const EARLY_START_MS = 10 * 60_000;
const NO_SHOW_GRACE_MS = 15 * 60_000;

/**
 * When the driver may arrive and start charging for an appointment starting at `start`: from
 * 10 min before to 15 min after. Not started by `until`, the appointment counts as a no-show.
 */
export function arrivalWindow(start: number) {
  return { from: start - EARLY_START_MS, until: start + NO_SHOW_GRACE_MS };
}

/** Whether charging can start from this appointment now, i.e. now is in its arrival window. */
export function canStartCharging(appointment: Appointment, now = Date.now()) {
  const { from, until } = arrivalWindow(appointment.start);
  return appointment.status === 'confirmed' && now >= from && now < until;
}

/** A confirmed appointment that has not ended yet. */
export function isUpcoming(appointment: Appointment, now = Date.now()) {
  return appointment.status === 'confirmed' && appointment.start + appointment.duration * 60_000 > now;
}

export function AppointmentsProvider({ children }: { children: ReactNode }) {
  const userId = useAuth().user?.id ?? null;
  const resource = useResource(userId, async () => {
    const [upcoming, past] = await Promise.all([
      get<AppointmentDto[]>(`/api/appointments${query({ scope: 'upcoming' })}`),
      get<AppointmentDto[]>(`/api/appointments${query({ scope: 'past' })}`),
    ]);
    return [...upcoming, ...past].map(toAppointment);
  });
  const appointments = resource.data ?? [];
  const { loading, error, reload } = resource;

  const value: AppointmentsContextValue = {
    appointments,
    loading,
    error,
    reload,
    addAppointment: async (request) => {
      const created = toAppointment(await post<AppointmentDto>('/api/appointments', request));
      resource.mutate((current) => [created, ...current]);
      return created;
    },
    cancelAppointment: async (id) => {
      const result = await post<CancelAppointmentResult>(`/api/appointments/${id}/cancel`);
      const cancelled = toAppointment(result.appointment);
      resource.mutate((current) => current.map((a) => (a.id === id ? cancelled : a)));
      return result.refunded;
    },
  };

  return <AppointmentsContext value={value}>{children}</AppointmentsContext>;
}

export function useAppointments() {
  const context = use(AppointmentsContext);
  if (!context) throw new Error('useAppointments must be used inside AppointmentsProvider');
  return context;
}
