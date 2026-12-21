import { router } from 'expo-router';
import { Pressable, StyleSheet, View } from 'react-native';

import { Button } from '@/components/button';
import { EmptyState } from '@/components/empty-state';
import { FilterButton } from '@/components/filter-button';
import { IconButton } from '@/components/icon-button';
import { StationCard } from '@/components/station-card';
import { TabScreen } from '@/components/tab-screen';
import { ThemedText } from '@/components/themed-text';
import { useLocation } from '@/hooks/use-location';
import { DEFAULT_FILTERS, matchesFilters, useStationFilters } from '@/hooks/use-station-filters';
import { useStations } from '@/hooks/use-stations';

export default function StationsScreen() {
  const { filters, setFilters } = useStationFilters();
  const { stations: all, loading, error, reload } = useStations();
  const stations = all.filter((station) => matchesFilters(station, filters));
  const empty = stations.length === 0;
  const location = useLocation();
  const nearby = location.position !== null;

  return (
    <TabScreen
      title="İstasyonlar"
      action={
        <IconButton
          variant="plain"
          icon="map"
          label="Haritada görüntüle"
          onPress={() => router.navigate('/map')}
        />
      }>
      <View style={styles.toolbar}>
        <ThemedText themeColor="onSurfaceVariant" style={styles.grow}>
          {loading && all.length === 0
            ? 'İstasyonlar yükleniyor…'
            : nearby
              ? `${stations.length} istasyon · size en yakın önce`
              : `İstanbul çevresinde ${stations.length} istasyon`}
        </ThemedText>
        <FilterButton />
      </View>

      {/* Without a position the list keeps the server's order; say how to get nearest-first. */}
      {(location.status === 'denied' || location.status === 'off') && (
        <Pressable
          role="button"
          onPress={location.request}
          style={({ pressed }) => [styles.locationHint, pressed && styles.pressed]}>
          <ThemedText type="bodySm" themeColor="primary">
            {location.status === 'denied'
              ? 'En yakın istasyonları görmek için konum izni verin'
              : 'En yakın istasyonları görmek için telefonunuzun konumunu açın'}
          </ThemedText>
        </Pressable>
      )}

      {stations.map((station) => (
        <StationCard key={station.id} station={station} />
      ))}

      {empty && error && (
        <EmptyState icon="ev_station" title="İstasyonlar yüklenemedi" message={error}>
          <Button variant="tonal" label="Tekrar dene" onPress={reload} />
        </EmptyState>
      )}

      {empty && !error && !loading && all.length === 0 && (
        <EmptyState
          icon="ev_station"
          title="Henüz istasyon yok"
          message="İstasyonlar eklendiğinde burada listelenir."
        />
      )}

      {empty && all.length > 0 && (
        <EmptyState
          icon="tune"
          title="Filtrelere uyan istasyon yok"
          message="Birkaç filtreyi kaldırarak tekrar deneyin.">
          <Button
            variant="tonal"
            label="Filtreleri temizle"
            onPress={() => setFilters(DEFAULT_FILTERS)}
          />
        </EmptyState>
      )}
    </TabScreen>
  );
}

const styles = StyleSheet.create({
  toolbar: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    gap: 8,
  },
  grow: {
    flex: 1,
  },
  locationHint: {
    paddingVertical: 4,
  },
  pressed: {
    opacity: 0.7,
  },
});
