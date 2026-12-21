import type { ConnectorDto, StationDetailDto, StationSummaryDto } from '@/lib/api/types';

export type Socket = 'type2' | 'ccs2' | 'chademo';
/** What the availability filter offers. */
export type Availability = 'available' | 'busy';
export type Usage = 'public' | 'restricted';

export type Station = {
  id: number;
  name: string;
  /** "2,4 km", or null when the phone's position is not known. */
  distance: string | null;
  /** The same in km, for sorting nearest first. */
  distanceKm: number | null;
  address: string;
  coordinate: { latitude: number; longitude: number };
  /** Highest output among the station's sockets. */
  powerKw: number;
  sockets: Socket[];
  /** Cheapest socket's price, or null when the operator publishes none. */
  pricePerKwh: number | null;
  availability: 'available' | 'busy' | 'offline';
  usage: Usage;
  green: boolean;
  favorite: boolean;
  networkName: string | null;
};

export type Connector = ConnectorDto;

/** A station with its sockets, as the detail and booking screens show it. */
export type StationDetail = Station & {
  city: string | null;
  connectors: Connector[];
  attribution: { provider: string; license: string | null } | null;
};

export const SOCKET_LABELS: Record<Socket, string> = {
  type2: 'Type 2',
  ccs2: 'CCS2',
  chademo: 'CHAdeMO',
};

/** AC or DC, as drivers know the socket types. */
export const SOCKET_CURRENT: Record<Socket, 'AC' | 'DC'> = {
  type2: 'AC',
  ccs2: 'DC',
  chademo: 'DC',
};

export const formatDistance = (km: number | null) =>
  km === null
    ? null
    : km < 1
      ? `${Math.round(km * 1000)} m`
      : `${km.toLocaleString('tr-TR', { maximumFractionDigits: 1 })} km`;

/** "8,90" */
export const formatMoney = (amount: number) =>
  amount.toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });

export function toStation(dto: StationSummaryDto): Station {
  return {
    id: dto.id,
    name: dto.name,
    distance: formatDistance(dto.distanceKm),
    distanceKm: dto.distanceKm,
    address: dto.address,
    coordinate: { latitude: dto.latitude, longitude: dto.longitude },
    powerKw: dto.maxPowerKw,
    sockets: dto.connectorTypes,
    pricePerKwh: dto.minPricePerKwh,
    availability: dto.availability,
    usage: dto.usage,
    green: dto.isGreen,
    favorite: dto.isFavorite,
    networkName: dto.networkName,
  };
}

export function toStationDetail(dto: StationDetailDto): StationDetail {
  const working = dto.connectors.filter((c) => c.status === 'available');
  const prices = dto.connectors.map((c) => c.pricePerKwh);
  return {
    id: dto.id,
    name: dto.name,
    distance: formatDistance(dto.distanceKm),
    distanceKm: dto.distanceKm,
    address: dto.address,
    city: dto.city,
    coordinate: { latitude: dto.latitude, longitude: dto.longitude },
    powerKw: Math.max(0, ...(working.length ? working : dto.connectors).map((c) => c.powerKw)),
    sockets: [...new Set(dto.connectors.map((c) => c.type))],
    pricePerKwh: prices.length ? Math.min(...prices) : null,
    availability: dto.availability,
    usage: dto.usage,
    green: dto.isGreen,
    favorite: dto.isFavorite,
    networkName: dto.networkName,
    connectors: dto.connectors,
    attribution: dto.attribution,
  };
}

export const isAvailable = (station: Pick<Station, 'availability'>) =>
  station.availability === 'available';

/** "Müsait", "Meşgul" or "Hizmet dışı". */
export const availabilityLabel = (station: Pick<Station, 'availability'>) =>
  station.availability === 'available'
    ? 'Müsait'
    : station.availability === 'busy'
      ? 'Meşgul'
      : 'Hizmet dışı';

/** One-line technical summary, e.g. "180 kW · CCS2, Type 2". */
export const stationSpecs = (station: Station) =>
  `${station.powerKw} kW · ${station.sockets.map((socket) => SOCKET_LABELS[socket]).join(', ')}`;

/** Price per kWh with the lira sign, e.g. "8,90 ₺/kWh". */
export const stationPrice = (station: Pick<Station, 'pricePerKwh'>) =>
  station.pricePerKwh === null ? '– ₺/kWh' : `${formatMoney(station.pricePerKwh)} ₺/kWh`;

/** Charging speed class drivers recognise: DC fast chargers vs AC wall boxes. */
export const stationSpeed = (station: Station) =>
  station.sockets.some((socket) => SOCKET_CURRENT[socket] === 'DC')
    ? { current: 'DC' as const, label: 'Hızlı' }
    : { current: 'AC' as const, label: 'Normal' };
