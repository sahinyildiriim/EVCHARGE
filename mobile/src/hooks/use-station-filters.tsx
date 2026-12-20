import { createContext, use, useState, type ReactNode } from 'react';

import type { Availability, Socket, Station, Usage } from '@/constants/stations';

/** Stops of the power range slider, in kW. The last one means "and above". */
export const POWER_STOPS = [0, 7, 22, 60, 90, 120, 360] as const;

export type StationFilters = {
  sockets: Socket[];
  /** Indexes into POWER_STOPS. */
  power: [min: number, max: number];
  availability: Availability | 'all';
  usage: Usage | null;
  greenOnly: boolean;
  favoritesOnly: boolean;
};

export const DEFAULT_FILTERS: StationFilters = {
  sockets: [],
  power: [0, POWER_STOPS.length - 1],
  availability: 'all',
  usage: null,
  greenOnly: false,
  favoritesOnly: false,
};

export function matchesFilters(station: Station, filters: StationFilters) {
  const [min, max] = filters.power;
  return (
    (filters.sockets.length === 0 || filters.sockets.some((s) => station.sockets.includes(s))) &&
    station.powerKw >= POWER_STOPS[min] &&
    (max === POWER_STOPS.length - 1 || station.powerKw <= POWER_STOPS[max]) &&
    (filters.availability === 'all' ||
      (filters.availability === 'available') === (station.availability === 'available')) &&
    (filters.usage === null || station.usage === filters.usage) &&
    (!filters.greenOnly || station.green) &&
    (!filters.favoritesOnly || station.favorite)
  );
}

/** How many filter groups differ from the defaults, for the badge on the filter button. */
export function countActiveFilters(filters: StationFilters) {
  return [
    filters.sockets.length > 0,
    filters.power[0] !== DEFAULT_FILTERS.power[0] || filters.power[1] !== DEFAULT_FILTERS.power[1],
    filters.availability !== 'all',
    filters.usage !== null,
    filters.greenOnly,
    filters.favoritesOnly,
  ].filter(Boolean).length;
}

type StationFiltersContextValue = {
  filters: StationFilters;
  setFilters: (filters: StationFilters) => void;
};

const StationFiltersContext = createContext<StationFiltersContextValue | null>(null);

export function StationFiltersProvider({ children }: { children: ReactNode }) {
  const [filters, setFilters] = useState(DEFAULT_FILTERS);

  return <StationFiltersContext value={{ filters, setFilters }}>{children}</StationFiltersContext>;
}

export function useStationFilters() {
  const context = use(StationFiltersContext);
  if (!context) throw new Error('useStationFilters must be used inside StationFiltersProvider');
  return context;
}
