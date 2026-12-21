import { useEffect, useRef, useState } from 'react';
import { Platform, StyleSheet, View } from 'react-native';
import MapView, { Marker, Polyline, type EdgePadding } from 'react-native-maps';

import { StationPin } from '@/components/station-pin';
import { Brand } from '@/constants/theme';
import type { Station } from '@/constants/stations';
import { useColorScheme } from '@/hooks/use-color-scheme';
import { distanceKm, type Coordinate } from '@/hooks/use-location';
import { useTheme } from '@/hooks/use-theme';

export type StationMapProps = {
  stations: Station[];
  selectedId: number | null;
  onSelect: (id: number | null) => void;
  /** Space the screen's overlays cover, so the map keeps its logo and centre clear of them. */
  padding: EdgePadding;
  /** The phone's position: shown as the blue dot, and the map opens around it. */
  userPosition: Coordinate | null;
  /** A driving route to draw; the map zooms to show all of it. */
  route: Coordinate[] | null;
  /** While navigating: the map follows the driver, turned to the road ahead. */
  follow?: { position: Coordinate; bearing: number } | null;
  /** Bumped by the "my location" button: zooms in on the driver, as soon as the position is known. */
  recenter?: number;
};

/** Street level, as Google Maps opens on the driver. */
const USER_ZOOM = 17.5;

/** Closest the button zooms in to: a few houses. */
const MAX_ZOOM = 20;
/** How much closer each tap gets once the map is already on the driver. */
const ZOOM_STEP = 1.5;
/** Apple Maps has no zoom levels; its camera height in metres plays the same part. */
const USER_ALTITUDE_M = 600;
const MIN_ALTITUDE_M = 120;

/**
 * Like Google Maps' "my location": the first tap brings the driver to the centre at street
 * level; tapping again while there zooms in further.
 */
async function zoomToUser(map: MapView, user: Coordinate) {
  const camera = await map.getCamera();
  const onUser = distanceKm(camera.center, user) * 1000 < 50;

  if (Platform.OS === 'ios' && camera.altitude !== undefined) {
    const altitude =
      onUser && camera.altitude <= USER_ALTITUDE_M * 1.1
        ? Math.max(MIN_ALTITUDE_M, camera.altitude / 2.5)
        : USER_ALTITUDE_M;
    map.animateCamera({ center: user, altitude, heading: 0, pitch: 0 }, { duration: 600 });
    return;
  }

  const zoom =
    onUser && (camera.zoom ?? 0) >= USER_ZOOM - 0.1
      ? Math.min(MAX_ZOOM, (camera.zoom ?? USER_ZOOM) + ZOOM_STEP)
      : USER_ZOOM;
  map.animateCamera({ center: user, zoom, heading: 0, pitch: 0 }, { duration: 600 });
}

/** Room kept below a drawn route for the station sheet that covers the bottom of the map. */
const SHEET_ROOM = 260;

const ISTANBUL = {
  latitude: 41.05,
  longitude: 29.06,
  latitudeDelta: 0.2,
  longitudeDelta: 0.2,
};

export function StationMap({
  stations,
  selectedId,
  onSelect,
  padding,
  userPosition,
  route,
  follow = null,
  recenter = 0,
}: StationMapProps) {
  const scheme = useColorScheme();
  const theme = useTheme();
  const mapRef = useRef<MapView>(null);
  // Open on the driver when the position is already known; otherwise on the city until it is.
  const [initialRegion] = useState(() =>
    userPosition ? { ...userPosition, latitudeDelta: 0.005, longitudeDelta: 0.005 } : ISTANBUL,
  );
  // Recenters asked for (the first fix counts as one) and the last one done.
  const centred = useRef(userPosition ? 0 : -1);

  useEffect(() => {
    const map = mapRef.current;
    if (!map || !userPosition || centred.current >= recenter) return;
    centred.current = recenter;
    void zoomToUser(map, userPosition);
  }, [recenter, userPosition]);

  const following = follow !== null;
  const followLat = follow?.position.latitude;
  const followLng = follow?.position.longitude;
  const followBearing = follow?.bearing;
  useEffect(() => {
    if (followLat === undefined || followLng === undefined) return;
    mapRef.current?.animateCamera(
      {
        center: { latitude: followLat, longitude: followLng },
        heading: followBearing ?? 0,
        pitch: 45,
        zoom: 17,
      },
      { duration: 800 },
    );
  }, [followLat, followLng, followBearing]);

  useEffect(() => {
    // While following, the camera stays on the driver; a new route only redraws the line.
    if (following || !route || route.length < 2) return;
    mapRef.current?.fitToCoordinates(route, {
      edgePadding: {
        top: padding.top + 40,
        right: 48,
        bottom: padding.bottom + SHEET_ROOM,
        left: 48,
      },
      animated: true,
    });
  }, [following, route, padding.top, padding.bottom]);

  const select = (station: Station) => {
    onSelect(station.id);
    // Like Google Maps: the pin moves to the centre and the zoom stays.
    mapRef.current?.animateCamera({ center: station.coordinate }, { duration: 400 });
  };

  return (
    <MapView
      ref={mapRef}
      style={StyleSheet.absoluteFill}
      initialRegion={initialRegion}
      mapPadding={padding}
      userInterfaceStyle={scheme === 'dark' ? 'dark' : 'light'}
      showsPointsOfInterests={false}
      toolbarEnabled={false}
      onPress={() => onSelect(null)}>
      {route && (
        <Polyline
          coordinates={route}
          strokeColor={theme.primary}
          strokeWidth={5}
          lineCap="round"
          lineJoin="round"
        />
      )}
      {stations.map((station) => (
        <StationMarker
          // Remounting redraws the marker; Android keeps a snapshot of custom markers.
          key={`${station.id}-${station.id === selectedId}`}
          station={station}
          selected={station.id === selectedId}
          onPress={() => select(station)}
        />
      ))}
      {userPosition && <UserMarker position={userPosition} />}
    </MapView>
  );
}

/**
 * The driver's blue dot, drawn by the app rather than the map so it stays above the station
 * pins instead of disappearing under them.
 */
function UserMarker({ position }: { position: Coordinate }) {
  // Snapshotted like the station markers: draw once, then stop for speed.
  const [tracksViewChanges, setTracksViewChanges] = useState(true);
  useEffect(() => {
    const timer = setTimeout(() => setTracksViewChanges(false), 500);
    return () => clearTimeout(timer);
  }, []);

  return (
    <Marker
      coordinate={position}
      anchor={{ x: 0.5, y: 0.5 }}
      tracksViewChanges={tracksViewChanges}
      zIndex={1000}
      tappable={false}
      accessibilityLabel="Konumunuz">
      <View style={styles.userHalo}>
        <View style={styles.userDot} />
      </View>
    </Marker>
  );
}

type StationMarkerProps = {
  station: Station;
  selected: boolean;
  onPress: () => void;
};

function StationMarker({ station, selected, onPress }: StationMarkerProps) {
  const size = selected ? 44 : 34;
  // The rotated pin pokes out of its box; this room keeps Android from clipping it.
  const room = size * 0.25;
  // The pin's point, as a fraction of the marker's height.
  const tip = (room + size / 2 + size * Math.SQRT1_2) / (size + room * 2);

  // Custom markers are snapshotted; keep updating until the icon has loaded, then stop for speed.
  const [tracksViewChanges, setTracksViewChanges] = useState(true);
  useEffect(() => {
    const timer = setTimeout(() => setTracksViewChanges(false), 800);
    return () => clearTimeout(timer);
  }, []);

  return (
    <Marker
      coordinate={station.coordinate}
      anchor={{ x: 0.5, y: tip }}
      tracksViewChanges={tracksViewChanges}
      zIndex={selected ? 2 : 1}
      onPress={(event) => {
        event.stopPropagation();
        onPress();
      }}
      accessibilityLabel={station.name}>
      <View style={{ padding: room }}>
        <StationPin
          color={station.availability === 'available' ? 'success' : 'danger'}
          size={size}
          selected={selected}
        />
      </View>
    </Marker>
  );
}

const styles = StyleSheet.create({
  userHalo: {
    width: 40,
    height: 40,
    borderRadius: 20,
    alignItems: 'center',
    justifyContent: 'center',
    backgroundColor: 'rgba(26, 115, 232, 0.22)',
  },
  userDot: {
    width: 20,
    height: 20,
    borderRadius: 10,
    borderWidth: 3,
    borderColor: '#FFFFFF',
    backgroundColor: Brand.userLocation,
    boxShadow: '0 1px 4px rgba(0, 0, 0, 0.3)',
  },
});
