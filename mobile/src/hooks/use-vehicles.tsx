import { createContext, use, type ReactNode } from 'react';

import { SOCKET_LABELS, type Socket } from '@/constants/stations';
import { useAuth } from '@/hooks/use-auth';
import { useResource } from '@/hooks/use-resource';
import { del, get, post } from '@/lib/api/client';
import type { SaveVehicleRequest, VehicleDto } from '@/lib/api/types';

export type Vehicle = {
  id: number;
  name: string;
  /** For display, e.g. "88,5". */
  batteryKwh: string;
  capacityKwh: number;
  connectorTypes: Socket[];
  /** e.g. "CCS2 · Type 2" */
  connectors: string;
  /** e.g. ["AC 11 kW", "DC 170 kW"] */
  charging: string[];
  isDefault: boolean;
};

const kw = (value: number) => value.toLocaleString('tr-TR', { maximumFractionDigits: 1 });

const toVehicle = (dto: VehicleDto): Vehicle => ({
  id: dto.id,
  name: dto.name,
  batteryKwh: kw(dto.batteryKwh),
  capacityKwh: dto.batteryKwh,
  connectorTypes: dto.connectorTypes,
  connectors: dto.connectorTypes.map((type) => SOCKET_LABELS[type]).join(' · '),
  charging: [
    ...(dto.maxAcKw ? [`AC ${kw(dto.maxAcKw)} kW`] : []),
    ...(dto.maxDcKw ? [`DC ${kw(dto.maxDcKw)} kW`] : []),
  ],
  isDefault: dto.isDefault,
});

type VehiclesContextValue = {
  vehicles: Vehicle[];
  loading: boolean;
  error: string | null;
  /** Used first when booking; null only when there are no vehicles. */
  defaultVehicleId: number | null;
  addVehicle: (vehicle: SaveVehicleRequest) => Promise<Vehicle>;
  removeVehicle: (id: number) => Promise<void>;
  setDefaultVehicle: (id: number) => Promise<void>;
  reload: () => Promise<void>;
};

const VehiclesContext = createContext<VehiclesContextValue | null>(null);

/** The signed-in driver's garage. The server keeps the default first. */
export function VehiclesProvider({ children }: { children: ReactNode }) {
  const userId = useAuth().user?.id ?? null;
  const resource = useResource(userId, async () =>
    (await get<VehicleDto[]>('/api/vehicles')).map(toVehicle),
  );
  const vehicles = resource.data ?? [];
  const { loading, error, reload } = resource;

  const value: VehiclesContextValue = {
    vehicles,
    loading,
    error,
    defaultVehicleId: vehicles.find((v) => v.isDefault)?.id ?? vehicles[0]?.id ?? null,
    addVehicle: async (vehicle) => {
      const added = toVehicle(await post<VehicleDto>('/api/vehicles', vehicle));
      resource.mutate((current) => [...current, added]);
      return added;
    },
    removeVehicle: async (id) => {
      await del(`/api/vehicles/${id}`);
      // Removing the default picks a new one on the server.
      await reload();
    },
    setDefaultVehicle: async (id) => {
      await post(`/api/vehicles/${id}/default`);
      resource.mutate((current) => current.map((v) => ({ ...v, isDefault: v.id === id })));
    },
    reload,
  };

  return <VehiclesContext value={value}>{children}</VehiclesContext>;
}

export function useVehicles() {
  const context = use(VehiclesContext);
  if (!context) throw new Error('useVehicles must be used inside VehiclesProvider');
  return context;
}
