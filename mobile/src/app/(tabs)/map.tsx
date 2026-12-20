import { router } from 'expo-router';
import { useState } from 'react';
import { StyleSheet, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';

import { Button } from '@/components/button';
import { Card } from '@/components/card';
import { FilterButton } from '@/components/filter-button';
import { IconButton } from '@/components/icon-button';
import { StationMap } from '@/components/station-map';
import { StationSummary } from '@/components/station-summary';
import { ThemedText } from '@/components/themed-text';
import type { Station } from '@/constants/stations';
import type { ThemeColor } from '@/constants/theme';
import { stationHref, bookHref } from '@/constants/routes';
import { matchesFilters, useStationFilters } from '@/hooks/use-station-filters';
import { useStations } from '@/hooks/use-stations';
import { useTheme } from '@/hooks/use-theme';

/** Rough height of the header bar, used to pad the map. */
const HEADER_HEIGHT = 64;

export default function MapScreen() {
  const theme = useTheme();
  const insets = useSafeAreaInsets();
  const { filters } = useStationFilters();
  const { stations: all, loading } = useStations();
  const stations = all.filter((station) => matchesFilters(station, filters));
  const [selectedId, setSelectedId] = useState<number | null>(null);
  // A station hidden by a newly applied filter is no longer selected.
  const selected = stations.find((station) => station.id === selectedId);

  const top = insets.top + 12;
  // The docked tab bar sits below the map, so the sheet only needs a margin.
  const bottom = 12;

  return (
    <View style={[styles.screen, { backgroundColor: theme.surface }]}>
      <StationMap
        stations={stations}
        selectedId={selected?.id ?? null}
        onSelect={setSelectedId}
        padding={{ top: top + HEADER_HEIGHT, right: 0, bottom, left: 0 }}
      />

      <Card style={[styles.header, { top }]}>
        <View style={styles.grow}>
          <ThemedText type="titleMd" role="heading">
            {loading && all.length === 0 ? 'Yükleniyor…' : `${stations.length} şarj noktası`}
          </ThemedText>
          <View style={styles.legend}>
            <LegendItem color="success" label="Müsait" />
            <LegendItem color="danger" label="Meşgul" />
          </View>
        </View>
        <FilterButton />
      </Card>

      {selected && (
        <StationSheet station={selected} bottom={bottom} onClose={() => setSelectedId(null)} />
      )}
    </View>
  );
}

function LegendItem({ color, label }: { color: ThemeColor; label: string }) {
  const theme = useTheme();

  return (
    <View style={styles.legendItem}>
      <View style={[styles.dot, { backgroundColor: theme[color] }]} />
      <ThemedText type="bodySm" themeColor="onSurfaceVariant">
        {label}
      </ThemedText>
    </View>
  );
}

type StationSheetProps = {
  station: Station;
  bottom: number;
  onClose: () => void;
};

/** Summary of the station picked on the map, floating above the tab bar. */
function StationSheet({ station, bottom, onClose }: StationSheetProps) {
  return (
    <Card style={[styles.sheet, { bottom }]}>
      <StationSummary
        station={station}
        trailing={<IconButton variant="tonal" icon="close" label="Kapat" onPress={onClose} />}
      />

      <View style={styles.sheetActions}>
        <Button
          variant="tonal"
          label="Detaylar"
          onPress={() => router.push(stationHref(station.id))}
          style={styles.grow}
        />
        <Button
          label="Randevu Al"
          onPress={() => router.push(bookHref(station.id))}
          style={styles.grow}
        />
      </View>
    </Card>
  );
}

const styles = StyleSheet.create({
  screen: {
    flex: 1,
  },
  // Floats over the map, so unlike other cards it needs a shadow to separate from it.
  header: {
    position: 'absolute',
    left: 12,
    right: 12,
    flexDirection: 'row',
    alignItems: 'center',
    gap: 12,
    paddingVertical: 10,
    paddingHorizontal: 14,
    boxShadow: '0 2px 10px rgba(0, 0, 0, 0.12)',
  },
  grow: {
    flex: 1,
  },
  legend: {
    flexDirection: 'row',
    gap: 12,
    marginTop: 2,
  },
  legendItem: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 6,
  },
  dot: {
    width: 8,
    height: 8,
    borderRadius: 4,
  },
  sheet: {
    position: 'absolute',
    left: 12,
    right: 12,
    gap: 14,
    boxShadow: '0 2px 14px rgba(0, 0, 0, 0.16)',
  },
  sheetActions: {
    flexDirection: 'row',
    gap: 10,
  },
});
