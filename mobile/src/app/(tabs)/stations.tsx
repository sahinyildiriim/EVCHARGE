import { router } from 'expo-router';
import { StyleSheet, View } from 'react-native';

import { Button } from '@/components/button';
import { EmptyState } from '@/components/empty-state';
import { FilterButton } from '@/components/filter-button';
import { IconButton } from '@/components/icon-button';
import { StationCard } from '@/components/station-card';
import { TabScreen } from '@/components/tab-screen';
import { ThemedText } from '@/components/themed-text';
import { DEFAULT_FILTERS, matchesFilters, useStationFilters } from '@/hooks/use-station-filters';
import { useStations } from '@/hooks/use-stations';

export default function StationsScreen() {
  const { filters, setFilters } = useStationFilters();
  const { stations: all, loading, error, reload } = useStations();
  const stations = all.filter((station) => matchesFilters(station, filters));
  const empty = stations.length === 0;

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
        <ThemedText themeColor="onSurfaceVariant">
          {loading && all.length === 0
            ? 'İstasyonlar yükleniyor…'
            : `İstanbul çevresinde ${stations.length} istasyon`}
        </ThemedText>
        <FilterButton />
      </View>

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
});
