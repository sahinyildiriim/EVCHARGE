import { router, useLocalSearchParams } from 'expo-router';
import { useEffect, useEffectEvent, useRef, useState } from 'react';
import { Platform, Pressable, StyleSheet, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';

import { Button } from '@/components/button';
import { Card } from '@/components/card';
import { ChargingBanner } from '@/components/charging-banner';
import { FilterButton } from '@/components/filter-button';
import { Icon } from '@/components/icon';
import { IconButton } from '@/components/icon-button';
import { StationMap } from '@/components/station-map';
import { StationSummary } from '@/components/station-summary';
import { ThemedText } from '@/components/themed-text';
import { bookHref, stationHref } from '@/constants/routes';
import { formatDistance, type Station } from '@/constants/stations';
import { Brand, BrandFill, type ThemeColor } from '@/constants/theme';
import { useLocation } from '@/hooks/use-location';
import { useNow } from '@/hooks/use-now';
import { matchesFilters, useStationFilters } from '@/hooks/use-station-filters';
import { useStations } from '@/hooks/use-stations';
import { useTheme } from '@/hooks/use-theme';
import { useToast } from '@/hooks/use-toast';
import {
  fetchRoute,
  formatDuration,
  formatTurnDistance,
  OFF_ROUTE_M,
  routeProgress,
  type Route,
  type RouteProgress,
} from '@/lib/routing';

/** Rough height of the header bar, used to pad the map. */
const HEADER_HEIGHT = 64;
/** A driver who keeps off the route is rerouted at most this often. */
const REROUTE_EVERY_MS = 10_000;

export default function MapScreen() {
  const theme = useTheme();
  const insets = useSafeAreaInsets();
  const { filters } = useStationFilters();
  const { stations: all, loading } = useStations();
  const { position, locate, setPrecise } = useLocation();
  const showToast = useToast();

  const [selectedId, setSelectedId] = useState<number | null>(null);
  const [routed, setRouted] = useState<{
    stationId: number;
    route: Route;
  } | null>(null);
  const [routingId, setRoutingId] = useState<number | null>(null);
  const [navigating, setNavigating] = useState(false);

  const stations = all.filter(
    (station) => matchesFilters(station, filters) || station.id === routed?.stationId,
  );
  // A station hidden by a newly applied filter is no longer selected.
  const selected = stations.find((station) => station.id === selectedId);
  // Only the selected station's route is drawn; picking another one hides it.
  const route = routed && routed.stationId === selected?.id ? routed.route : null;
  const progress = navigating && route && position ? routeProgress(route, position) : null;

  const startNavigation = () => setNavigating(true);
  const endNavigation = () => {
    setNavigating(false);
    setRouted(null);
  };
  // Turn-by-turn needs a fix every few metres; the rest of the app does with far fewer.
  useEffect(() => {
    setPrecise(navigating);
    return () => setPrecise(false);
  }, [navigating, setPrecise]);

  // Other screens open the map with ?route=<station id> to show the way there.
  const { route: routeParam } = useLocalSearchParams<{ route?: string }>();
  const [handledParam, setHandledParam] = useState<string | undefined>();
  if (routeParam !== handledParam) {
    setHandledParam(routeParam);
    if (routeParam) {
      setSelectedId(Number(routeParam));
      setNavigating(false);
      setRouted(null);
      setRoutingId(Number(routeParam));
    }
  }

  // Asked for with `routingId`, from the sheet's button or another screen; done once the
  // station is loaded.
  const routingStation = all.find((station) => station.id === routingId) ?? null;
  const fetchRouteTo = useEffectEvent((station: Station) => {
    if (routeParam) router.setParams({ route: undefined });
    (position ? Promise.resolve(position) : locate())
      .then((from) => {
        if (from) return fetchRoute(from, station.coordinate);
        throw new Error('Yol tarifi için konumunuza izin verin ve konumu açın.');
      })
      .then((found) => setRouted({ stationId: station.id, route: found }))
      .catch((e: unknown) =>
        showToast(e instanceof Error ? e.message : 'Yol tarifi alınamadı.', {
          tone: 'warning',
        }),
      )
      .finally(() => setRoutingId(null));
  });
  const routingStationId = routingStation?.id ?? null;
  useEffect(() => {
    if (routingStationId === null) return;
    const station = all.find((s) => s.id === routingStationId);
    if (station) fetchRouteTo(station);
    // `all` changes with every position; only a new request should fetch.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [routingStationId]);

  // Off the route: ask for a new one from where the driver is.
  const offRoute = progress !== null && !progress.arrived && progress.offRouteM > OFF_ROUTE_M;
  const lastReroute = useRef(0);
  const reroute = useEffectEvent(() => {
    if (!position || !selected || Date.now() - lastReroute.current < REROUTE_EVERY_MS) return;
    lastReroute.current = Date.now();
    const stationId = selected.id;
    fetchRoute(position, selected.coordinate)
      .then((found) => setRouted({ stationId, route: found }))
      // Keeps the old route; the next position tries again.
      .catch(() => {});
  });
  useEffect(() => {
    if (offRoute) reroute();
  }, [offRoute, position]);

  // "My location": zoom in on the driver, asking for the position first when it is not known.
  const [recenter, setRecenter] = useState(0);
  const goToMyLocation = () => {
    setRecenter((n) => n + 1);
    if (!position) {
      void locate().then((found) => {
        if (!found) {
          showToast('Konumunuzu görmek için konum izni verin ve konumu açın.', {
            tone: 'warning',
          });
        }
      });
    }
  };

  const top = insets.top + 12;
  // The docked tab bar sits below the map, so the sheet only needs a margin.
  const bottom = 12;

  return (
    <View style={[styles.screen, { backgroundColor: theme.surface }]}>
      <StationMap
        stations={stations}
        selectedId={selected?.id ?? null}
        onSelect={(id) => {
          if (!navigating) setSelectedId(id);
        }}
        padding={{ top: top + HEADER_HEIGHT, right: 0, bottom, left: 0 }}
        userPosition={position}
        route={route?.coordinates ?? null}
        follow={progress && position ? { position, bearing: progress.bearing } : null}
        recenter={recenter}
      />

      {progress && selected ? (
        <>
          <NextTurn progress={progress} top={top} />
          <NavigationSheet
            station={selected}
            progress={progress}
            bottom={bottom}
            onEnd={endNavigation}
          />
        </>
      ) : (
        <>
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

          <ChargingBanner style={[styles.banner, { top: top + HEADER_HEIGHT + 8 }]} />

          <View style={[styles.bottomStack, { bottom }]} pointerEvents="box-none">
            {Platform.OS !== 'web' && <LocateButton onPress={goToMyLocation} />}
            {selected && (
              <StationSheet
                station={selected}
                route={route}
                routing={routingId === selected.id}
                waitingForPosition={navigating && !position}
                onRoute={() => setRoutingId(selected.id)}
                onStart={startNavigation}
                onClose={() => {
                  setSelectedId(null);
                  endNavigation();
                }}
              />
            )}
          </View>
        </>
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
  /** The route drawn to this station, if asked for. */
  route: Route | null;
  routing: boolean;
  waitingForPosition: boolean;
  onRoute: () => void;
  onStart: () => void;
  onClose: () => void;
};

/** Summary of the station picked on the map, floating above the tab bar. */
function StationSheet({
  station,
  route,
  routing,
  waitingForPosition,
  onRoute,
  onStart,
  onClose,
}: StationSheetProps) {
  const theme = useTheme();

  return (
    <Card style={[styles.sheet, styles.stacked]}>
      <StationSummary
        station={station}
        trailing={<IconButton variant="tonal" icon="close" label="Kapat" onPress={onClose} />}
      />

      {route ? (
        <View style={[styles.route, { backgroundColor: theme.fill }]}>
          <Icon name="directions_car" size={20} color={theme.primary} />
          <View style={styles.grow}>
            <ThemedText type="titleMd">{formatDuration(route.durationS)}</ThemedText>
            <ThemedText type="bodySm" themeColor="onSurfaceVariant">
              {formatDistance(route.distanceM / 1000)} · araçla
            </ThemedText>
          </View>
          <Button
            size="sm"
            label={waitingForPosition ? 'Konum bekleniyor…' : 'Başlat'}
            icon="navigation"
            disabled={waitingForPosition}
            onPress={onStart}
          />
        </View>
      ) : (
        <Button
          variant="outline"
          label={routing ? 'Yol tarifi alınıyor…' : 'Yol tarifi'}
          icon="route"
          disabled={routing}
          onPress={onRoute}
        />
      )}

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

/** Round "my location" button, as on Google Maps. */
function LocateButton({ onPress }: { onPress: () => void }) {
  const theme = useTheme();

  return (
    <Pressable
      role="button"
      aria-label="Konumuma git"
      onPress={onPress}
      style={({ pressed }) => [
        styles.locate,
        { backgroundColor: theme.surfaceLowest },
        pressed && styles.pressed,
      ]}>
      <Icon name="my_location" size={22} color={theme.primary} />
    </Pressable>
  );
}

/** The instruction to follow next, at the top of the map while navigating. */
function NextTurn({ progress, top }: { progress: RouteProgress; top: number }) {
  const { next, toNextM, arrived, offRouteM } = progress;
  const rerouting = !arrived && offRouteM > OFF_ROUTE_M;

  return (
    <View style={[styles.turn, BrandFill, { top }]}>
      <Icon
        name={arrived ? 'flag' : rerouting ? 'route' : next.icon}
        size={36}
        color={Brand.onBrand}
      />
      <View style={styles.grow}>
        {!arrived && !rerouting && (
          <ThemedText type="titleLg" style={styles.onBrand}>
            {formatTurnDistance(toNextM)}
          </ThemedText>
        )}
        <ThemedText type="titleMd" style={styles.onBrand}>
          {arrived
            ? 'İstasyona vardınız'
            : rerouting
              ? 'Rota yeniden hesaplanıyor…'
              : next.instruction}
        </ThemedText>
        {!arrived && !rerouting && next.road && (
          <ThemedText type="bodySm" style={styles.onBrand} numberOfLines={1}>
            {next.road}
          </ThemedText>
        )}
      </View>
    </View>
  );
}

type NavigationSheetProps = {
  station: Station;
  progress: RouteProgress;
  bottom: number;
  onEnd: () => void;
};

/** Time and distance left, and the way out of navigation. */
function NavigationSheet({ station, progress, bottom, onEnd }: NavigationSheetProps) {
  const now = useNow(30_000);
  const arrival = new Date(now + progress.remainingS * 1000).toLocaleTimeString('tr-TR', {
    hour: '2-digit',
    minute: '2-digit',
  });

  return (
    <Card style={[styles.sheet, styles.navigationSheet, { bottom }]}>
      <View style={styles.grow}>
        <ThemedText type="bodySm" themeColor="onSurfaceVariant" numberOfLines={1}>
          {station.name}
        </ThemedText>
        {progress.arrived ? (
          <ThemedText type="titleMd">Şarja hazırsınız</ThemedText>
        ) : (
          <>
            <ThemedText type="titleMd">
              {formatDuration(progress.remainingS)} · {formatDistance(progress.remainingM / 1000)}
            </ThemedText>
            <ThemedText type="bodySm" themeColor="onSurfaceVariant">
              Varış {arrival}
            </ThemedText>
          </>
        )}
      </View>
      <Button
        variant={progress.arrived ? 'primary' : 'tonal'}
        label={progress.arrived ? 'Tamam' : 'Bitir'}
        onPress={onEnd}
      />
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
  banner: {
    position: 'absolute',
    left: 12,
    right: 12,
    boxShadow: '0 2px 10px rgba(0, 0, 0, 0.12)',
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
  bottomStack: {
    position: 'absolute',
    left: 12,
    right: 12,
    gap: 12,
  },
  // In the bottom stack, under the "my location" button.
  stacked: {
    position: 'relative',
    left: 0,
    right: 0,
  },
  locate: {
    alignSelf: 'flex-end',
    width: 48,
    height: 48,
    borderRadius: 24,
    alignItems: 'center',
    justifyContent: 'center',
    boxShadow: '0 2px 10px rgba(0, 0, 0, 0.18)',
  },
  pressed: {
    opacity: 0.7,
  },
  navigationSheet: {
    flexDirection: 'row',
    alignItems: 'center',
  },
  route: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 12,
    padding: 12,
    borderRadius: 14,
  },
  onBrand: {
    color: Brand.onBrand,
  },
  turn: {
    position: 'absolute',
    left: 12,
    right: 12,
    flexDirection: 'row',
    alignItems: 'center',
    gap: 14,
    paddingVertical: 14,
    paddingHorizontal: 16,
    borderRadius: 20,
    boxShadow: '0 2px 14px rgba(0, 0, 0, 0.2)',
  },
});
