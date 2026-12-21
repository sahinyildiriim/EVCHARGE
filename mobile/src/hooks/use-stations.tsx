import { createContext, use, useState, type ReactNode } from 'react';

import { formatDistance, toStation, toStationDetail, type Station } from '@/constants/stations';
import { useAuth } from '@/hooks/use-auth';
import { distanceKm, useLocation, type Coordinate } from '@/hooks/use-location';
import { useResource } from '@/hooks/use-resource';
import { ApiError, del, get, put, query } from '@/lib/api/client';
import type { Page, StationDetailDto, StationSummaryDto } from '@/lib/api/types';

/** The API's largest page; a city has a few hundred stations, so one or two pages. */
const PAGE_SIZE = 500;

type StationsContextValue = {
  stations: Station[];
  loading: boolean;
  /** Why the list could not be loaded, or null. */
  error: string | null;
  reload: () => Promise<void>;
  getStation: (id: number) => Station | undefined;
  isFavorite: (id: number, fallback?: boolean) => boolean;
  /** Flips the favourite at once; resolves to the new value, or throws if the save failed. */
  toggleFavorite: (id: number) => Promise<boolean>;
};

const NO_CHANGES = new Map<number, boolean>();

const StationsContext = createContext<StationsContextValue | null>(null);

/** The station with its distance from the phone, worked out here so moving needs no reload. */
function withDistance<T extends Station>(station: T, position: Coordinate | null): T {
  if (!position) return station;
  const km = distanceKm(position, station.coordinate);
  return { ...station, distanceKm: km, distance: formatDistance(km) };
}

async function fetchAllStations() {
  const all: StationSummaryDto[] = [];
  for (let page = 1; ; page++) {
    const result = await get<Page<StationSummaryDto>>(
      `/api/stations${query({ page, pageSize: PAGE_SIZE })}`,
    );
    all.push(...result.items);
    if (all.length >= result.total || result.items.length === 0) return all;
  }
}

/**
 * Every station, loaded once after sign-in, nearest first when the phone's position is known.
 * The list and the map filter it on the phone, so changing a filter is instant.
 */
export function StationsProvider({ children }: { children: ReactNode }) {
  const userId = useAuth().user?.id ?? null;
  const { position } = useLocation();
  const resource = useResource(userId, async () => (await fetchAllStations()).map(toStation));
  const stations = resource.data ?? [];
  const { loading, error, reload } = resource;
  // Favourites changed since the list was loaded, over what the server sent; per user.
  const [changed, setChanged] = useState<{ userId: string | null; map: Map<number, boolean> }>({
    userId: null,
    map: new Map(),
  });
  const favorites = changed.userId === userId ? changed.map : NO_CHANGES;

  const isFavorite = (id: number, fallback = false) =>
    favorites.get(id) ?? stations.find((s) => s.id === id)?.favorite ?? fallback;

  const merged = stations.map((station) =>
    withDistance({ ...station, favorite: favorites.get(station.id) ?? station.favorite }, position),
  );
  if (position) merged.sort((a, b) => (a.distanceKm ?? 0) - (b.distanceKm ?? 0));

  const setFavorite = (id: number, value: boolean) =>
    setChanged((current) => ({
      userId,
      map: new Map(current.userId === userId ? current.map : []).set(id, value),
    }));

  const value: StationsContextValue = {
    stations: merged,
    loading,
    error,
    reload,
    getStation: (id) => merged.find((station) => station.id === id),
    isFavorite,
    toggleFavorite: async (id) => {
      const next = !isFavorite(id);
      setFavorite(id, next);
      try {
        if (next) await put(`/api/stations/${id}/favorite`);
        else await del(`/api/stations/${id}/favorite`);
        return next;
      } catch (e) {
        setFavorite(id, !next);
        throw e;
      }
    },
  };

  return <StationsContext value={value}>{children}</StationsContext>;
}

export function useStations() {
  const context = use(StationsContext);
  if (!context) throw new Error('useStations must be used inside StationsProvider');
  return context;
}

/** One station with its sockets, fresh from the API; the favourite follows the shared state. */
export function useStationDetail(id: number) {
  const { isFavorite } = useStations();
  const { position } = useLocation();
  const valid = Number.isInteger(id) && id > 0;
  const resource = useResource(valid ? `station:${id}` : null, async () => {
    try {
      return toStationDetail(await get<StationDetailDto>(`/api/stations/${id}`));
    } catch (e) {
      // A missing station is an answer, not an error to retry.
      if (e instanceof ApiError && e.status === 404) return null;
      throw e;
    }
  });
  const detail = resource.data ?? null;
  const station =
    detail && withDistance({ ...detail, favorite: isFavorite(detail.id, detail.favorite) }, position);
  return {
    station,
    loading: resource.loading,
    error: resource.error,
    notFound: !valid || resource.data === null,
    reload: resource.reload,
  };
}
