import { router, useLocalSearchParams } from 'expo-router';
import { ActivityIndicator, StyleSheet, View } from 'react-native';

import { Button } from '@/components/button';
import { Card } from '@/components/card';
import { EmptyState } from '@/components/empty-state';
import { Icon } from '@/components/icon';
import { IconButton } from '@/components/icon-button';
import { Divider, ListRow } from '@/components/list-row';
import { StackScreen } from '@/components/stack-screen';
import { ThemedText } from '@/components/themed-text';
import {
  availabilityLabel,
  formatMoney,
  isAvailable,
  SOCKET_CURRENT,
  SOCKET_LABELS,
  stationPrice,
  type Connector,
} from '@/constants/stations';
import { bookHref } from '@/constants/routes';
import { openDirections } from '@/constants/directions';
import { useStationDetail, useStations } from '@/hooks/use-stations';
import { useTheme } from '@/hooks/use-theme';
import { useToast } from '@/hooks/use-toast';
import { errorMessage } from '@/lib/api/client';

export default function StationScreen() {
  const theme = useTheme();
  const { id } = useLocalSearchParams<{ id: string }>();
  const { toggleFavorite } = useStations();
  const showToast = useToast();
  const { station, loading, error, notFound, reload } = useStationDetail(Number(id));

  if (!station && (loading || error)) {
    return (
      <StackScreen title="İstasyon" backHref="/stations">
        {loading ? (
          <ActivityIndicator style={styles.loading} />
        ) : (
          <EmptyState icon="ev_station" title="İstasyon yüklenemedi" message={error ?? ''}>
            <Button variant="tonal" label="Tekrar dene" onPress={reload} />
          </EmptyState>
        )}
      </StackScreen>
    );
  }

  if (!station || notFound) {
    return (
      <StackScreen title="İstasyon" backHref="/stations">
        <EmptyState
          icon="ev_station"
          title="İstasyon bulunamadı"
          message="Bu istasyon kaldırılmış olabilir.">
          <Button
            variant="tonal"
            label="İstasyonlara dön"
            onPress={() => router.replace('/stations')}
          />
        </EmptyState>
      </StackScreen>
    );
  }

  const available = isAvailable(station);
  const meta = [
    station.usage === 'public' ? 'Halka açık' : 'Kısıtlı kullanım',
    station.networkName,
    station.distance,
  ].filter(Boolean);

  return (
    <StackScreen
      title="İstasyon"
      backHref="/stations"
      action={
        <IconButton
          variant="plain"
          icon={station.favorite ? 'favorite' : 'favorite_border'}
          color={theme.danger}
          label={station.favorite ? 'Favorilerden çıkar' : 'Favorilere ekle'}
          selected={station.favorite}
          onPress={() =>
            toggleFavorite(station.id).then(
              (favorite) =>
                showToast(favorite ? 'Favorilere eklendi' : 'Favorilerden çıkarıldı', {
                  tone: 'info',
                  icon: favorite ? 'favorite' : 'favorite_border',
                }),
              (e) => showToast(errorMessage(e), { tone: 'warning' }),
            )
          }
        />
      }
      footer={
        <Button
          label="Randevu al"
          disabled={station.availability === 'offline'}
          onPress={() => router.push(bookHref(station.id))}
          style={styles.grow}
        />
      }>
      <View style={styles.hero}>
        <ThemedText type="displayLg" role="heading">
          {station.name}
        </ThemedText>
        <View style={styles.meta}>
          <View
            style={[styles.dot, { backgroundColor: available ? theme.success : theme.danger }]}
          />
          <ThemedText type="labelMd" themeColor={available ? 'success' : 'danger'}>
            {availabilityLabel(station)}
          </ThemedText>
          <ThemedText themeColor="onSurfaceVariant">· {meta.join(' · ')}</ThemedText>
        </View>
        {station.green && (
          <View style={styles.meta}>
            <Icon name="eco" size={16} color={theme.success} />
            <ThemedText themeColor="onSurfaceVariant">Yenilenebilir enerjiyle şarj</ThemedText>
          </View>
        )}
      </View>

      {/* Key facts in one strip, read left to right like a spec sheet. */}
      <Card style={styles.stats}>
        <Stat value={`${station.powerKw} kW`} label="Maks. güç" />
        <View style={[styles.statDivider, { backgroundColor: theme.outlineVariant }]} />
        <Stat value={stationPrice(station)} label="Fiyat" />
        <View style={[styles.statDivider, { backgroundColor: theme.outlineVariant }]} />
        <Stat value={`${station.connectors.length}`} label="Soket" />
      </Card>

      <Card style={styles.section}>
        <ThemedText type="titleMd" themeColor="onSurface">
          Soketler
        </ThemedText>
        {station.connectors.map((connector, index) => (
          <View key={connector.id}>
            {index > 0 && <Divider />}
            <ListRow
              icon="electrical_services"
              title={`${SOCKET_LABELS[connector.type]} · ${SOCKET_CURRENT[connector.type]}`}
              subtitle={`${connector.powerKw} kW · ${formatMoney(connector.pricePerKwh)} ₺/kWh`}
              trailing={<ConnectorStatus connector={connector} />}
            />
          </View>
        ))}
      </Card>

      <Card style={styles.section}>
        <ThemedText type="titleMd" themeColor="onSurface">
          Konum ve bilgiler
        </ThemedText>
        <ListRow
          icon="map"
          title="Adres"
          subtitle={[station.address, station.city].filter(Boolean).join(', ')}
        />
        <Divider />
        <ListRow icon="calendar_month" title="Çalışma saatleri" subtitle="Her gün 7/24 açık" />
        <Divider />
        <ListRow icon="credit_card" title="Ödeme" subtitle="Uygulama ile kart veya RFID kart" />
        <Button
          variant="outline"
          label="Yol tarifi al"
          icon="directions"
          onPress={() => openDirections(station)}
          style={styles.directions}
        />
      </Card>

      {station.attribution && (
        <ThemedText type="bodySm" themeColor="onSurfaceVariant" style={styles.attribution}>
          İstasyon bilgileri: {station.attribution.provider}
          {station.attribution.license ? ` (${station.attribution.license})` : ''}
        </ThemedText>
      )}
    </StackScreen>
  );
}

function ConnectorStatus({ connector }: { connector: Connector }) {
  const [label, color] =
    connector.status === 'outOfService'
      ? (['Hizmet dışı', 'onSurfaceVariant'] as const)
      : connector.inUse
        ? (['Meşgul', 'danger'] as const)
        : (['Müsait', 'success'] as const);
  return (
    <ThemedText type="labelMd" themeColor={color}>
      {label}
    </ThemedText>
  );
}

function Stat({ value, label }: { value: string; label: string }) {
  return (
    <View style={styles.stat}>
      <ThemedText type="titleLg">{value}</ThemedText>
      <ThemedText type="bodySm" themeColor="onSurfaceVariant">
        {label}
      </ThemedText>
    </View>
  );
}

const styles = StyleSheet.create({
  grow: {
    flex: 1,
  },
  hero: {
    gap: 6,
    paddingTop: 4,
  },
  meta: {
    flexDirection: 'row',
    alignItems: 'center',
    flexWrap: 'wrap',
    gap: 6,
  },
  dot: {
    width: 8,
    height: 8,
    borderRadius: 4,
  },
  stats: {
    flexDirection: 'row',
    alignItems: 'center',
    paddingVertical: 14,
    paddingHorizontal: 0,
  },
  statDivider: {
    width: StyleSheet.hairlineWidth,
    alignSelf: 'stretch',
  },
  stat: {
    flex: 1,
    alignItems: 'center',
    gap: 2,
  },
  section: {
    gap: 4,
  },
  directions: {
    marginTop: 8,
  },
  attribution: {
    textAlign: 'center',
  },
  loading: {
    marginTop: 48,
  },
});
