import type { IconName } from '@/components/icon';
import { distanceKm, type Coordinate } from '@/hooks/use-location';

/**
 * OSRM's public demo server: driving routes from OpenStreetMap data, no key needed. It is meant
 * for light use; a production app should run its own OSRM or use a paid routing API.
 */
const OSRM_URL = 'https://router.project-osrm.org/route/v1/driving';
const TIMEOUT_MS = 15_000;

/** One instruction of the route: what to do at its start point, and the road up to the next. */
export type RouteStep = {
  /** "Sağa dönün" */
  instruction: string;
  /** The road the step follows, if it has a name. */
  road: string | null;
  icon: IconName;
  /** Index in `Route.coordinates` of the point where the instruction applies. */
  startIndex: number;
};

export type Route = {
  /** The road to follow, from the start to the destination. */
  coordinates: Coordinate[];
  /** Metres along the route from the start to each point of `coordinates`. */
  along: number[];
  steps: RouteStep[];
  distanceM: number;
  durationS: number;
};

type OsrmManeuver = {
  type: string;
  modifier?: string;
  exit?: number;
};

type OsrmStep = {
  name: string;
  maneuver: OsrmManeuver;
  geometry: { coordinates: [longitude: number, latitude: number][] };
};

type OsrmResponse = {
  code: string;
  routes?: {
    distance: number;
    duration: number;
    legs: { steps: OsrmStep[] }[];
  }[];
};

/** A driving route from `from` to `to`. Throws with a Turkish message when there is none. */
export async function fetchRoute(from: Coordinate, to: Coordinate): Promise<Route> {
  const points = `${from.longitude},${from.latitude};${to.longitude},${to.latitude}`;
  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), TIMEOUT_MS);
  let body: OsrmResponse;
  try {
    const response = await fetch(
      `${OSRM_URL}/${points}?overview=false&steps=true&geometries=geojson`,
      { signal: controller.signal },
    );
    body = (await response.json()) as OsrmResponse;
  } catch {
    throw new Error('Yol tarifi alınamadı. İnternet bağlantınızı kontrol edin.');
  } finally {
    clearTimeout(timer);
  }

  const route = body.code === 'Ok' ? body.routes?.[0] : undefined;
  const osrmSteps = route?.legs.flatMap((leg) => leg.steps) ?? [];
  if (!route || osrmSteps.length === 0) {
    throw new Error('Bu istasyona araçla gidilebilecek bir yol bulunamadı.');
  }

  // Each step's line starts where the previous one ends; joined, they are the whole route.
  const coordinates: Coordinate[] = [];
  const steps: RouteStep[] = [];
  for (const step of osrmSteps) {
    const line = step.geometry.coordinates.map(([longitude, latitude]) => ({ latitude, longitude }));
    const startIndex = Math.max(0, coordinates.length - 1);
    coordinates.push(...(coordinates.length > 0 ? line.slice(1) : line));
    steps.push({ ...describe(step.maneuver), road: step.name || null, startIndex });
  }

  const along = [0];
  for (let i = 1; i < coordinates.length; i++) {
    along.push(along[i - 1] + distanceKm(coordinates[i - 1], coordinates[i]) * 1000);
  }

  return { coordinates, along, steps, distanceM: route.distance, durationS: route.duration };
}

const TURNS: Record<string, { text: string; icon: IconName }> = {
  uturn: { text: 'U dönüşü yapın', icon: 'u_turn_left' },
  'sharp right': { text: 'Keskin sağa dönün', icon: 'turn_sharp_right' },
  right: { text: 'Sağa dönün', icon: 'turn_right' },
  'slight right': { text: 'Hafif sağa dönün', icon: 'turn_slight_right' },
  straight: { text: 'Düz devam edin', icon: 'straight' },
  'slight left': { text: 'Hafif sola dönün', icon: 'turn_slight_left' },
  left: { text: 'Sola dönün', icon: 'turn_left' },
  'sharp left': { text: 'Keskin sola dönün', icon: 'turn_sharp_left' },
};

const isRight = (modifier = '') => modifier.includes('right');
const isLeft = (modifier = '') => modifier.includes('left');

/** OSRM's maneuver, in words and an arrow. */
function describe({ type, modifier, exit }: OsrmManeuver): { instruction: string; icon: IconName } {
  const turn = TURNS[modifier ?? 'straight'] ?? TURNS.straight;
  const side = isRight(modifier) ? 'sağdan' : isLeft(modifier) ? 'soldan' : null;

  switch (type) {
    case 'depart':
      return { instruction: 'Yola çıkın', icon: 'navigation' };
    case 'arrive':
      return { instruction: 'İstasyona vardınız', icon: 'flag' };
    case 'roundabout':
    case 'rotary':
    case 'roundabout turn':
      return {
        instruction: exit ? `Göbekli kavşaktan ${exit}. çıkışı alın` : 'Göbekli kavşağa girin',
        icon: 'roundabout_right',
      };
    case 'exit roundabout':
    case 'exit rotary':
      return { instruction: 'Kavşaktan çıkın', icon: 'roundabout_right' };
    case 'fork':
      return { instruction: side ? `Ayrımda ${side} devam edin` : 'Ayrımda devam edin', icon: turn.icon };
    case 'merge':
      return { instruction: side ? `Yola ${side} katılın` : 'Yola katılın', icon: turn.icon };
    case 'on ramp':
      return { instruction: side ? `Bağlantı yoluna ${side} girin` : 'Bağlantı yoluna girin', icon: turn.icon };
    case 'off ramp':
      return { instruction: side ? `Çıkışı ${side} alın` : 'Çıkışı alın', icon: turn.icon };
    case 'end of road':
    case 'turn':
      return { instruction: turn.text, icon: turn.icon };
    default:
      // continue, new name, notification: following the road; only a real turn is worth saying.
      return { instruction: turn.text, icon: turn.icon };
  }
}

/** Farther than this from every point of the route, the driver has left it. */
export const OFF_ROUTE_M = 60;
/** Closer than this to the end, the driver has arrived. */
const ARRIVED_M = 30;

export type RouteProgress = {
  /** The next instruction to follow. */
  next: RouteStep;
  /** Metres along the road to it. */
  toNextM: number;
  remainingM: number;
  remainingS: number;
  /** How far the driver is from the route. */
  offRouteM: number;
  arrived: boolean;
  /** Direction of the road at the driver, in degrees from north, to turn the map. */
  bearing: number;
};

/** Where the driver is along the route. */
export function routeProgress(route: Route, position: Coordinate): RouteProgress {
  const { coordinates, along, steps } = route;
  let nearest = 0;
  let nearestM = Infinity;
  coordinates.forEach((point, index) => {
    const metres = distanceKm(point, position) * 1000;
    if (metres < nearestM) {
      nearest = index;
      nearestM = metres;
    }
  });

  const last = coordinates.length - 1;
  const total = along[last];
  const remainingM = Math.max(0, total - along[nearest]);
  // The first instruction still ahead; at the end, the arrival.
  const next = steps.find((step, i) => i > 0 && step.startIndex > nearest) ?? steps[steps.length - 1];
  const ahead = coordinates[Math.min(nearest + 1, last)];
  const behind = coordinates[nearest === last ? Math.max(0, last - 1) : nearest];

  return {
    next,
    toNextM: Math.max(0, along[next.startIndex] - along[nearest]),
    remainingM,
    remainingS: total > 0 ? (route.durationS * remainingM) / total : 0,
    offRouteM: nearestM,
    arrived: distanceKm(coordinates[last], position) * 1000 < ARRIVED_M,
    bearing: bearing(behind, ahead),
  };
}

function bearing(from: Coordinate, to: Coordinate) {
  const rad = (deg: number) => (deg * Math.PI) / 180;
  const dLng = rad(to.longitude - from.longitude);
  const y = Math.sin(dLng) * Math.cos(rad(to.latitude));
  const x =
    Math.cos(rad(from.latitude)) * Math.sin(rad(to.latitude)) -
    Math.sin(rad(from.latitude)) * Math.cos(rad(to.latitude)) * Math.cos(dLng);
  return ((Math.atan2(y, x) * 180) / Math.PI + 360) % 360;
}

/** "12 dk", "1 sa 5 dk" */
export function formatDuration(seconds: number) {
  const minutes = Math.max(1, Math.round(seconds / 60));
  const hours = Math.floor(minutes / 60);
  return hours > 0 ? `${hours} sa ${minutes % 60} dk` : `${minutes} dk`;
}

/** Distance to the next turn: "350 m", "1,2 km". */
export function formatTurnDistance(metres: number) {
  if (metres < 1000) return `${Math.max(10, Math.round(metres / 10) * 10)} m`;
  return `${(metres / 1000).toFixed(1).replace('.', ',')} km`;
}
