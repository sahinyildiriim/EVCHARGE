import { useEffect, useRef, useState } from 'react';
import { StyleSheet, View } from 'react-native';
import MapView, { Marker, type EdgePadding } from 'react-native-maps';

import { StationPin } from '@/components/station-pin';
import type { Station } from '@/constants/stations';
import { useColorScheme } from '@/hooks/use-color-scheme';

export type StationMapProps = {
  stations: Station[];
  selectedId: number | null;
  onSelect: (id: number | null) => void;
  /** Space the screen's overlays cover, so the map keeps its logo and centre clear of them. */
  padding: EdgePadding;
};

const ISTANBUL = {
  latitude: 41.05,
  longitude: 29.06,
  latitudeDelta: 0.2,
  longitudeDelta: 0.2,
};

export function StationMap({ stations, selectedId, onSelect, padding }: StationMapProps) {
  const scheme = useColorScheme();
  const mapRef = useRef<MapView>(null);

  const select = (station: Station) => {
    onSelect(station.id);
    mapRef.current?.animateToRegion(
      { ...station.coordinate, latitudeDelta: 0.06, longitudeDelta: 0.06 },
      400,
    );
  };

  return (
    <MapView
      ref={mapRef}
      style={StyleSheet.absoluteFill}
      initialRegion={ISTANBUL}
      mapPadding={padding}
      userInterfaceStyle={scheme === 'dark' ? 'dark' : 'light'}
      showsPointsOfInterests={false}
      toolbarEnabled={false}
      onPress={() => onSelect(null)}>
      {stations.map((station) => (
        <StationMarker
          // Remounting redraws the marker; Android keeps a snapshot of custom markers.
          key={`${station.id}-${station.id === selectedId}`}
          station={station}
          selected={station.id === selectedId}
          onPress={() => select(station)}
        />
      ))}
    </MapView>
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
