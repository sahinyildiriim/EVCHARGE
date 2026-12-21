import * as Location from 'expo-location';
import { createContext, use, useEffect, useState, type ReactNode } from 'react';
import { Linking, Platform } from 'react-native';

import { useAuth } from '@/hooks/use-auth';

export type Coordinate = { latitude: number; longitude: number };

/**
 * `asking`: the permission prompt or the first fix is pending. `denied`: the driver said no.
 * `off`: allowed, but the phone's location services are switched off.
 */
export type LocationStatus = 'asking' | 'granted' | 'denied' | 'off';

type LocationContextValue = {
  /** Where the phone is, or null until known. */
  position: Coordinate | null;
  status: LocationStatus;
  /** Asks again, or opens the app's settings when the phone no longer shows the prompt. */
  request: () => Promise<void>;
  /**
   * A fresh fix right now, asking for permission and for location services first when needed.
   * Null when the driver says no.
   */
  locate: () => Promise<Coordinate | null>;
  /** Follows every few metres with the best accuracy, for turn-by-turn directions. */
  setPrecise: (precise: boolean) => void;
};

const LocationContext = createContext<LocationContextValue | null>(null);

/** Moves smaller than this do not change the order of the stations, so they are not reported. */
const DISTANCE_INTERVAL_M = 100;
/** While navigating, the arrow on the map should move with the car. */
const PRECISE_INTERVAL_M = 5;

const toCoordinate = (location: Location.LocationObject): Coordinate => ({
  latitude: location.coords.latitude,
  longitude: location.coords.longitude,
});

/**
 * The phone's position, asked for once the driver is signed in and followed while the app is in
 * use, so the station list can sort by distance and the map can draw routes.
 */
export function LocationProvider({ children }: { children: ReactNode }) {
  const signedIn = useAuth().status === 'signedIn';
  const [position, setPosition] = useState<Coordinate | null>(null);
  const [status, setStatus] = useState<LocationStatus>('asking');
  const [canAskAgain, setCanAskAgain] = useState(true);
  // Bumped by request() to start following again after a new permission.
  const [attempt, setAttempt] = useState(0);
  const [precise, setPrecise] = useState(false);

  useEffect(() => {
    if (!signedIn) return;
    let alive = true;
    let subscription: Location.LocationSubscription | null = null;

    (async () => {
      try {
        const permission = await Location.requestForegroundPermissionsAsync();
        if (!alive) return;
        setCanAskAgain(permission.canAskAgain);
        if (permission.status !== 'granted') {
          setStatus('denied');
          return;
        }
        if (!(await Location.hasServicesEnabledAsync())) {
          if (alive) setStatus('off');
          return;
        }
        setStatus('granted');

        // The last known fix is instant; the watch then delivers a fresh one.
        const last = await Location.getLastKnownPositionAsync();
        if (alive && last) setPosition(toCoordinate(last));

        const watch = await Location.watchPositionAsync(
          precise
            ? {
                accuracy: Location.Accuracy.BestForNavigation,
                distanceInterval: PRECISE_INTERVAL_M,
              }
            : { accuracy: Location.Accuracy.Balanced, distanceInterval: DISTANCE_INTERVAL_M },
          (location) => setPosition(toCoordinate(location)),
        );
        if (alive) subscription = watch;
        else watch.remove();
      } catch {
        // No fix, e.g. services turned off mid-way: the app works without a position.
        if (alive) setStatus('off');
      }
    })();

    return () => {
      alive = false;
      subscription?.remove();
    };
  }, [attempt, precise, signedIn]);

  const value: LocationContextValue = {
    position,
    status,
    request: async () => {
      if (status === 'denied' && !canAskAgain) {
        await Linking.openSettings();
        return;
      }
      setStatus('asking');
      setAttempt((n) => n + 1);
    },
    locate: async () => {
      try {
        let permission = await Location.getForegroundPermissionsAsync();
        if (permission.status !== 'granted' && permission.canAskAgain) {
          permission = await Location.requestForegroundPermissionsAsync();
        }
        setCanAskAgain(permission.canAskAgain);
        if (permission.status !== 'granted') {
          setStatus('denied');
          if (!permission.canAskAgain) await Linking.openSettings();
          return null;
        }
        if (!(await Location.hasServicesEnabledAsync())) {
          // Android shows its own "turn on location" dialog; it throws when the driver declines.
          if (Platform.OS === 'android') await Location.enableNetworkProviderAsync();
          else {
            setStatus('off');
            return null;
          }
        }
        const fix = toCoordinate(
          await Location.getCurrentPositionAsync({ accuracy: Location.Accuracy.High }),
        );
        setPosition(fix);
        if (status !== 'granted') {
          // Start following too, now that it is allowed.
          setStatus('asking');
          setAttempt((n) => n + 1);
        }
        return fix;
      } catch {
        setStatus('off');
        return null;
      }
    },
    setPrecise,
  };

  return <LocationContext value={value}>{children}</LocationContext>;
}

export function useLocation() {
  const context = use(LocationContext);
  if (!context) throw new Error('useLocation must be used inside LocationProvider');
  return context;
}

/** Straight-line distance in km (haversine), enough to sort stations in a city. */
export function distanceKm(a: Coordinate, b: Coordinate) {
  const rad = (deg: number) => (deg * Math.PI) / 180;
  const dLat = rad(b.latitude - a.latitude);
  const dLng = rad(b.longitude - a.longitude);
  const h =
    Math.sin(dLat / 2) ** 2 +
    Math.cos(rad(a.latitude)) * Math.cos(rad(b.latitude)) * Math.sin(dLng / 2) ** 2;
  return 2 * 6371 * Math.asin(Math.sqrt(h));
}
