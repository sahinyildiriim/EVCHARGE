import { router } from 'expo-router';
import { Pressable, StyleSheet, View } from 'react-native';

import { Icon } from '@/components/icon';
import { ThemedText } from '@/components/themed-text';
import { stationHref } from '@/constants/routes';
import {
  availabilityLabel,
  isAvailable,
  SOCKET_LABELS,
  stationPrice,
  stationSpeed,
  type Station,
} from '@/constants/stations';
import { Radius } from '@/constants/theme';
import { useStations } from '@/hooks/use-stations';
import { useTheme } from '@/hooks/use-theme';
import { useToast } from '@/hooks/use-toast';
import { errorMessage } from '@/lib/api/client';

/**
 * Station in the list. Built around the two things a driver decides on: how fast it charges
 * (the power tile on the left) and whether it is free now (the status line). Sockets and the
 * price sit in a footer, where they are compared once a station looks promising.
 */
export function StationCard({ station }: { station: Station }) {
  const theme = useTheme();
  const showToast = useToast();
  const { toggleFavorite } = useStations();
  const available = isAvailable(station);
  const status = availabilityLabel(station);
  const speed = stationSpeed(station);
  const fast = speed.current === 'DC';
  const [price, unit] = stationPrice(station).split('/');

  return (
    // The favourite button is a sibling laid over the card, not a child of it: on the web
    // both are <button>s, and a button inside a button is invalid HTML.
    <View
      style={[
        styles.card,
        { backgroundColor: theme.surfaceLowest, borderColor: theme.outlineVariant },
      ]}>
      <Pressable
        role="button"
        aria-label={[station.name, status, `${station.powerKw} kW`, station.distance]
          .filter(Boolean)
          .join(', ')}
        onPress={() => router.push(stationHref(station.id))}
        style={({ pressed }) => pressed && { backgroundColor: theme.surfaceLow }}>
        <View style={styles.body}>
          {/* DC fast chargers get the brand tint, AC ones stay neutral. */}
          <View style={[styles.power, { backgroundColor: fast ? theme.primaryTint : theme.fill }]}>
            <ThemedText type="headlineMd" themeColor={fast ? 'primary' : 'onSurface'}>
              {station.powerKw}
            </ThemedText>
            <ThemedText type="bodySm" themeColor={fast ? 'primary' : 'onSurfaceVariant'}>
              kW
            </ThemedText>
            <ThemedText
              type="labelMd"
              themeColor={fast ? 'primary' : 'onSurfaceVariant'}
              style={styles.speed}>
              {speed.current} · {speed.label}
            </ThemedText>
          </View>

          <View style={styles.info}>
            <View style={styles.titleRow}>
              <ThemedText type="titleMd" numberOfLines={2} style={styles.grow}>
                {station.name}
              </ThemedText>
            </View>

            <ThemedText type="bodySm" themeColor="onSurfaceVariant" numberOfLines={1}>
              {station.address}
            </ThemedText>

            <View style={styles.status}>
              <View
                style={[
                  styles.pill,
                  { backgroundColor: available ? `${theme.success}1F` : theme.dangerTint },
                ]}>
                <View
                  style={[
                    styles.dot,
                    { backgroundColor: available ? theme.success : theme.danger },
                  ]}
                />
                <ThemedText type="labelMd" themeColor={available ? 'success' : 'danger'}>
                  {status}
                </ThemedText>
              </View>
              {station.distance && (
                <>
                  <Icon name="location_on" size={14} color={theme.onSurfaceVariant} />
                  <ThemedText type="bodySm" themeColor="onSurfaceVariant">
                    {station.distance}
                  </ThemedText>
                </>
              )}
              {station.usage === 'restricted' && (
                <ThemedText type="bodySm" themeColor="onSurfaceVariant">
                  · Kısıtlı erişim
                </ThemedText>
              )}
            </View>
          </View>
        </View>

        <View style={[styles.footer, { borderColor: theme.outlineVariant }]}>
          <View style={styles.sockets}>
            {station.sockets.map((socket) => (
              <View key={socket} style={[styles.socket, { borderColor: theme.outlineVariant }]}>
                <ThemedText type="labelMd" themeColor="onSurfaceVariant">
                  {SOCKET_LABELS[socket]}
                </ThemedText>
              </View>
            ))}
            {station.green && (
              <View style={styles.green}>
                <Icon name="eco" size={14} color={theme.success} />
                <ThemedText type="labelMd" themeColor="success">
                  Yeşil
                </ThemedText>
              </View>
            )}
          </View>
          <ThemedText type="titleMd" style={styles.price}>
            {price}
            <ThemedText type="bodySm" themeColor="onSurfaceVariant">
              /{unit}
            </ThemedText>
          </ThemedText>
        </View>
      </Pressable>
      <Pressable
        role="button"
        aria-label={station.favorite ? 'Favorilerden çıkar' : 'Favorilere ekle'}
        aria-pressed={station.favorite}
        hitSlop={12}
        onPress={() =>
          toggleFavorite(station.id).then(
            (favorite) =>
              showToast(favorite ? 'Favorilere eklendi' : 'Favorilerden çıkarıldı', {
                tone: 'info',
                icon: favorite ? 'favorite' : 'favorite_border',
              }),
            (error) => showToast(errorMessage(error), { tone: 'warning' }),
          )
        }
        style={({ pressed }) => [styles.favorite, pressed && styles.pressed]}>
        <Icon
          name={station.favorite ? 'favorite' : 'favorite_border'}
          size={22}
          color={station.favorite ? theme.danger : theme.onSurfaceVariant}
        />
      </Pressable>
    </View>
  );
}

const styles = StyleSheet.create({
  card: {
    borderWidth: StyleSheet.hairlineWidth,
    borderRadius: Radius.xl,
    overflow: 'hidden',
  },
  body: {
    flexDirection: 'row',
    gap: 14,
    padding: 14,
  },
  power: {
    width: 72,
    alignItems: 'center',
    justifyContent: 'center',
    paddingVertical: 10,
    borderRadius: Radius.lg,
  },
  speed: {
    marginTop: 4,
    fontSize: 11,
    lineHeight: 14,
  },
  info: {
    flex: 1,
    gap: 4,
  },
  // Leaves room for the favourite button laid over the top-right corner.
  titleRow: {
    flexDirection: 'row',
    alignItems: 'flex-start',
    paddingRight: 28,
  },
  grow: {
    flex: 1,
  },
  pressed: {
    opacity: 0.5,
  },
  favorite: {
    position: 'absolute',
    top: 8,
    right: 8,
    width: 36,
    height: 36,
    alignItems: 'center',
    justifyContent: 'center',
  },
  status: {
    flexDirection: 'row',
    alignItems: 'center',
    flexWrap: 'wrap',
    gap: 4,
    marginTop: 4,
  },
  pill: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 5,
    paddingHorizontal: 8,
    paddingVertical: 2,
    marginRight: 6,
    borderRadius: 999,
  },
  dot: {
    width: 6,
    height: 6,
    borderRadius: 3,
  },
  footer: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 8,
    paddingHorizontal: 14,
    paddingVertical: 10,
    borderTopWidth: StyleSheet.hairlineWidth,
  },
  sockets: {
    flex: 1,
    flexDirection: 'row',
    alignItems: 'center',
    flexWrap: 'wrap',
    gap: 6,
  },
  socket: {
    paddingHorizontal: 8,
    paddingVertical: 2,
    borderWidth: 1,
    borderRadius: Radius.sm - 2,
  },
  green: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 3,
    marginLeft: 2,
  },
  price: {
    fontVariant: ['tabular-nums'],
  },
});
