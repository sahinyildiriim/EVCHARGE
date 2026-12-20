import { useState } from 'react';
import { ActivityIndicator, Pressable, StyleSheet, View } from 'react-native';

import { Button } from '@/components/button';
import { Card } from '@/components/card';
import { EmptyState } from '@/components/empty-state';
import { Icon, type IconName } from '@/components/icon';
import { StackScreen } from '@/components/stack-screen';
import { ThemedText } from '@/components/themed-text';
import { formatMoney } from '@/constants/stations';
import { useResource } from '@/hooks/use-resource';
import { useTheme } from '@/hooks/use-theme';
import { get, query } from '@/lib/api/client';
import type { ChargingStatistics } from '@/lib/api/types';

const MONTH_LABELS = ['Oca', 'Şub', 'Mar', 'Nis', 'May', 'Haz', 'Tem', 'Ağu', 'Eyl', 'Eki', 'Kas', 'Ara'];
const MONTHS_SHOWN = 6;

const CHART_HEIGHT = 160;

const formatNumber = (n: number) => Math.round(n).toLocaleString('tr-TR');
const formatKwh = (n: number) => n.toLocaleString('tr-TR', { maximumFractionDigits: 1 });

export default function StatisticsScreen() {
  const theme = useTheme();
  const resource = useResource('statistics', () =>
    get<ChargingStatistics>(`/api/me/statistics${query({ months: MONTHS_SHOWN })}`),
  );
  const stats = resource.data ?? null;
  const { error, reload: load } = resource;
  const [selectedIndex, setSelected] = useState<number | null>(null);

  if (!stats) {
    return (
      <StackScreen title="Şarj İstatistiklerim" backHref="/profile">
        {error ? (
          <EmptyState icon="monitoring" title="İstatistikler yüklenemedi" message={error}>
            <Button variant="tonal" label="Tekrar dene" onPress={load} />
          </EmptyState>
        ) : (
          <ActivityIndicator style={styles.loading} />
        )}
      </StackScreen>
    );
  }

  const months = stats.months.map((m) => ({
    label: MONTH_LABELS[m.month - 1],
    kwh: m.energyKwh,
    cost: m.amount,
    sessions: m.sessionCount,
    average: m.averagePricePerKwh,
  }));
  // The current month is picked first.
  const selected = selectedIndex ?? months.length - 1;
  const max = Math.max(1, ...months.map((m) => m.kwh));
  const month = months[selected];

  return (
    <StackScreen title="Şarj İstatistiklerim" backHref="/profile">
      <ThemedText themeColor="onSurfaceVariant">Son {MONTHS_SHOWN} ay</ThemedText>

      <View style={styles.tiles}>
        <StatTile icon="bolt" value={`${formatKwh(stats.totalEnergyKwh)} kWh`} label="Toplam enerji" />
        <StatTile icon="payments" value={`${formatNumber(stats.totalAmount)} ₺`} label="Toplam harcama" />
      </View>
      <View style={styles.tiles}>
        <StatTile icon="ev_station" value={`${stats.totalSessions}`} label="Şarj sayısı" />
        <StatTile
          icon="local_offer"
          value={`${formatNumber(stats.totalDiscount)} ₺`}
          label="Kampanya indirimi"
        />
      </View>

      {month && (
        <Card style={styles.chartCard}>
          <View>
            <ThemedText type="titleMd" themeColor="onSurface">
              Aylık enerji (kWh)
            </ThemedText>
            <ThemedText type="bodySm" themeColor="onSurfaceVariant">
              Ayrıntı için bir aya dokunun
            </ThemedText>
          </View>

          <View style={styles.chart}>
            {/* Recessive baseline; the bars carry the data. */}
            <View style={[styles.baseline, { backgroundColor: theme.outlineVariant }]} />
            {months.map((m, index) => {
              const isSelected = index === selected;
              return (
                <Pressable
                  key={`${m.label}-${index}`}
                  role="button"
                  aria-label={`${m.label}: ${formatKwh(m.kwh)} kWh, ${formatNumber(m.cost)} lira, ${m.sessions} şarj`}
                  aria-selected={isSelected}
                  onPress={() => setSelected(index)}
                  style={styles.column}>
                  {/* Only the picked month is labelled, so the chart stays quiet. */}
                  <ThemedText
                    type="monoMd"
                    themeColor="onSurface"
                    style={[styles.value, !isSelected && styles.hidden]}>
                    {formatKwh(m.kwh)}
                  </ThemedText>
                  <View
                    style={[
                      styles.bar,
                      {
                        height: Math.max(2, (m.kwh / max) * (CHART_HEIGHT - 24)),
                        backgroundColor: theme.accent,
                        opacity: isSelected ? 1 : 0.35,
                      },
                    ]}
                  />
                </Pressable>
              );
            })}
          </View>
          <View style={styles.labels}>
            {months.map((m, index) => (
              <ThemedText
                key={`${m.label}-${index}`}
                type="bodySm"
                themeColor={index === selected ? 'onSurface' : 'onSurfaceVariant'}
                style={styles.monthLabel}>
                {m.label}
              </ThemedText>
            ))}
          </View>

          <View style={[styles.detail, { backgroundColor: theme.surfaceLow }]}>
            <Detail label="Enerji" value={`${formatKwh(month.kwh)} kWh`} />
            <Detail label="Harcama" value={`${formatNumber(month.cost)} ₺`} />
            <Detail label="Şarj" value={`${month.sessions}`} />
            <Detail
              label="Ort. fiyat"
              value={month.average === null ? '–' : `${formatMoney(month.average)} ₺`}
            />
          </View>
        </Card>
      )}
    </StackScreen>
  );
}

function StatTile({ icon, value, label }: { icon: IconName; value: string; label: string }) {
  const theme = useTheme();

  return (
    <Card style={styles.tile}>
      <Icon name={icon} size={20} color={theme.onSurfaceVariant} />
      <ThemedText type="headlineMd" themeColor="onSurface">
        {value}
      </ThemedText>
      <ThemedText type="bodySm" themeColor="onSurfaceVariant">
        {label}
      </ThemedText>
    </Card>
  );
}

function Detail({ label, value }: { label: string; value: string }) {
  return (
    <View style={styles.detailItem}>
      <ThemedText type="bodySm" themeColor="onSurfaceVariant">
        {label}
      </ThemedText>
      <ThemedText type="monoMd" themeColor="onSurface">
        {value}
      </ThemedText>
    </View>
  );
}

const styles = StyleSheet.create({
  tiles: {
    flexDirection: 'row',
    gap: 10,
  },
  tile: {
    flex: 1,
    gap: 4,
  },
  chartCard: {
    gap: 12,
  },
  chart: {
    height: CHART_HEIGHT,
    flexDirection: 'row',
    alignItems: 'flex-end',
    gap: 2,
  },
  baseline: {
    position: 'absolute',
    left: 0,
    right: 0,
    bottom: 0,
    height: 1,
  },
  column: {
    flex: 1,
    alignItems: 'center',
    justifyContent: 'flex-end',
    height: '100%',
    gap: 4,
  },
  value: {
    textAlign: 'center',
  },
  hidden: {
    opacity: 0,
  },
  bar: {
    width: '56%',
    borderTopLeftRadius: 4,
    borderTopRightRadius: 4,
  },
  labels: {
    flexDirection: 'row',
    gap: 2,
    marginTop: -4,
  },
  monthLabel: {
    flex: 1,
    textAlign: 'center',
  },
  detail: {
    flexDirection: 'row',
    justifyContent: 'space-between',
    padding: 12,
    borderRadius: 14,
  },
  detailItem: {
    gap: 2,
  },
  loading: {
    marginTop: 48,
  },
});
