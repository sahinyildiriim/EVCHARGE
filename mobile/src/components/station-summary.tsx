import type { ReactNode } from 'react';
import { StyleSheet, View } from 'react-native';

import { Icon } from '@/components/icon';
import { ThemedText } from '@/components/themed-text';
import {
  availabilityLabel,
  isAvailable,
  stationPrice,
  stationSpecs,
  type Station,
} from '@/constants/stations';
import { useTheme } from '@/hooks/use-theme';

type StationSummaryProps = {
  station: Station;
  /** Shown at the right of the name, e.g. a chevron or a close button. */
  trailing?: ReactNode;
};

/**
 * What a driver scans a station for, in reading order: name, whether it is free and how far
 * it is, then power, sockets and price. Shared by the station list and the map.
 */
export function StationSummary({ station, trailing }: StationSummaryProps) {
  const theme = useTheme();
  const available = isAvailable(station);

  return (
    <View style={styles.summary}>
      <View style={styles.row}>
        <ThemedText type="titleLg" numberOfLines={1} style={styles.grow}>
          {station.name}
        </ThemedText>
        {station.favorite && <Icon name="favorite" size={16} color={theme.danger} />}
        {trailing}
      </View>

      <View style={styles.row}>
        <View
          style={[styles.dot, { backgroundColor: available ? theme.success : theme.danger }]}
        />
        <ThemedText type="labelMd" themeColor={available ? 'success' : 'danger'}>
          {availabilityLabel(station)}
        </ThemedText>
        <ThemedText type="bodySm" themeColor="onSurfaceVariant" numberOfLines={1}>
          {station.distance ? `· ${station.distance}` : ''}
          {station.usage === 'restricted' ? ' · Kısıtlı erişim' : ''}
        </ThemedText>
        {station.green && <Icon name="eco" size={14} color={theme.success} />}
      </View>

      <View style={styles.row}>
        <ThemedText themeColor="onSurfaceVariant" numberOfLines={1} style={styles.grow}>
          {stationSpecs(station)}
        </ThemedText>
        <ThemedText type="monoMd">{stationPrice(station)}</ThemedText>
      </View>
    </View>
  );
}

const styles = StyleSheet.create({
  summary: {
    gap: 4,
  },
  row: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 6,
  },
  grow: {
    flex: 1,
  },
  dot: {
    width: 8,
    height: 8,
    borderRadius: 4,
  },
});
