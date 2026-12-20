import { router } from 'expo-router';
import { useState, type ReactNode } from 'react';
import { Pressable, StyleSheet, View } from 'react-native';

import { Card } from '@/components/card';
import { Button } from '@/components/button';
import { Icon, type IconName } from '@/components/icon';
import { OptionRow } from '@/components/option-row';
import { RangeSlider } from '@/components/range-slider';
import { StackScreen } from '@/components/stack-screen';
import { ThemedText } from '@/components/themed-text';
import type { Availability, Socket } from '@/constants/stations';
import type { ThemeColor } from '@/constants/theme';
import {
  DEFAULT_FILTERS,
  matchesFilters,
  POWER_STOPS,
  useStationFilters,
} from '@/hooks/use-station-filters';
import { useStations } from '@/hooks/use-stations';
import { useTheme } from '@/hooks/use-theme';

const SOCKET_OPTIONS: { socket: Socket; label: string }[] = [
  { socket: 'type2', label: 'Type 2 · AC' },
  { socket: 'ccs2', label: 'CCS2 · DC' },
  { socket: 'chademo', label: 'CHAdeMO · DC' },
];

const AVAILABILITY_OPTIONS: { value: Availability | 'all'; label: string; color?: ThemeColor }[] = [
  { value: 'available', label: 'Müsait', color: 'success' },
  { value: 'busy', label: 'Meşgul', color: 'danger' },
  { value: 'all', label: 'Tümü' },
];

const POWER_LABELS = POWER_STOPS.map((kw, i) =>
  i === POWER_STOPS.length - 1 ? `${kw}+` : `${kw}`,
);

export default function FilterScreen() {
  const theme = useTheme();
  const { filters, setFilters } = useStationFilters();
  // Changes stay here until "Uygula", so backing out leaves the list as it was.
  const [draft, setDraft] = useState(filters);
  const resultCount = useStations().stations.filter((station) =>
    matchesFilters(station, draft),
  ).length;

  const toggleSocket = (socket: Socket) =>
    setDraft({
      ...draft,
      sockets: draft.sockets.includes(socket)
        ? draft.sockets.filter((s) => s !== socket)
        : [...draft.sockets, socket],
    });

  const apply = () => {
    setFilters(draft);
    router.dismissTo('/stations');
  };

  return (
    <StackScreen
      title="Filtrele"
      backHref="/stations"
      footer={
        <>
          <Button variant="tonal" label="Temizle" onPress={() => setDraft(DEFAULT_FILTERS)} />
          <Button label={`${resultCount} istasyonu göster`} onPress={apply} style={styles.grow} />
        </>
      }>
      <FilterSection title="Soket tipi">
        {SOCKET_OPTIONS.map(({ socket, label }) => (
          <OptionRow
            key={socket}
            kind="checkbox"
            label={label}
            selected={draft.sockets.includes(socket)}
            onPress={() => toggleSocket(socket)}
            leading={<LeadingIcon icon="electrical_services" color="onSurfaceVariant" />}
          />
        ))}
      </FilterSection>

      <FilterSection title="Güç aralığı (kW)">
        <RangeSlider
          label="Güç aralığı"
          labels={POWER_LABELS}
          value={draft.power}
          onChange={(power) => setDraft({ ...draft, power })}
        />
      </FilterSection>

      <FilterSection title="Uygunluk">
        {AVAILABILITY_OPTIONS.map(({ value, label, color }) => (
          <OptionRow
            key={value}
            kind="radio"
            label={label}
            selected={draft.availability === value}
            onPress={() => setDraft({ ...draft, availability: value })}
            leading={color && <StatusDot color={color} />}
          />
        ))}
      </FilterSection>

      <FilterSection title="Kullanım tipi">
        <OptionRow
          kind="radio"
          label="Halka açık"
          selected={draft.usage === 'public'}
          onPress={() => setDraft({ ...draft, usage: draft.usage === 'public' ? null : 'public' })}
        />
        <OptionRow
          kind="radio"
          label="Kısıtlı kullanım"
          selected={draft.usage === 'restricted'}
          onPress={() =>
            setDraft({ ...draft, usage: draft.usage === 'restricted' ? null : 'restricted' })
          }
        />
      </FilterSection>

      <Card style={styles.section}>
        <OptionRow
          kind="checkbox"
          label="Yalnızca yeşil enerji"
          selected={draft.greenOnly}
          onPress={() => setDraft({ ...draft, greenOnly: !draft.greenOnly })}
          leading={<LeadingIcon icon="eco" color="success" />}
        />
        <View style={[styles.divider, { backgroundColor: theme.outlineVariant }]} />
        <OptionRow
          kind="checkbox"
          label="Yalnızca favoriler"
          selected={draft.favoritesOnly}
          onPress={() => setDraft({ ...draft, favoritesOnly: !draft.favoritesOnly })}
          leading={<LeadingIcon icon="favorite" color="danger" />}
        />
      </Card>
    </StackScreen>
  );
}

function FilterSection({ title, children }: { title: string; children: ReactNode }) {
  const theme = useTheme();

  return (
    <Card style={styles.section}>
      <ThemedText type="titleMd" themeColor="onSurface">
        {title}
      </ThemedText>
      <View
        style={[styles.divider, styles.titleDivider, { backgroundColor: theme.outlineVariant }]}
      />
      {children}
    </Card>
  );
}

function StatusDot({ color }: { color: ThemeColor }) {
  const theme = useTheme();
  return <View style={[styles.statusDot, { backgroundColor: theme[color] }]} />;
}

function LeadingIcon({ icon, color }: { icon: IconName; color: ThemeColor }) {
  const theme = useTheme();
  return <Icon name={icon} size={22} color={theme[color]} />;
}

const styles = StyleSheet.create({
  grow: {
    flex: 1,
  },
  section: {
    gap: 4,
    paddingVertical: 12,
  },
  divider: {
    height: StyleSheet.hairlineWidth,
  },
  statusDot: {
    width: 10,
    height: 10,
    marginHorizontal: 6,
    borderRadius: 5,
  },
  titleDivider: {
    marginTop: 8,
    marginBottom: 8,
  },
  pressed: {
    opacity: 0.85,
  },
});
