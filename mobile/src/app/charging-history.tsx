import { router } from 'expo-router';
import { ActivityIndicator, Pressable, StyleSheet, View } from 'react-native';

import { Button } from '@/components/button';
import { Card } from '@/components/card';
import { Chip } from '@/components/chip';
import { EmptyState } from '@/components/empty-state';
import { IconTile } from '@/components/icon-tile';
import { StackScreen } from '@/components/stack-screen';
import { ThemedText } from '@/components/themed-text';
import { chargingHref, formatKwh } from '@/constants/charging';
import { formatDateTime } from '@/constants/format';
import { formatMoney, SOCKET_LABELS } from '@/constants/stations';
import { useUser } from '@/hooks/use-auth';
import { fetchSessions } from '@/hooks/use-charging';
import { useResource } from '@/hooks/use-resource';
import type { SessionDto } from '@/lib/api/types';

export default function ChargingHistoryScreen() {
  const user = useUser();
  const { data: sessions, error, reload } = useResource(`sessions:${user.id}`, () =>
    fetchSessions(),
  );

  return (
    <StackScreen title="Şarj Geçmişi" backHref="/profile">
      {!sessions && !error && <ActivityIndicator style={styles.loading} />}

      {!sessions && error && (
        <EmptyState icon="history" title="Şarj geçmişi yüklenemedi" message={error}>
          <Button variant="tonal" label="Tekrar dene" onPress={reload} />
        </EmptyState>
      )}

      {sessions?.length === 0 && (
        <EmptyState
          icon="ev_station"
          title="Henüz şarj yok"
          message="Randevu saatinizde Randevular sekmesinden şarjı başlatabilirsiniz.">
          <Button
            variant="tonal"
            label="Randevularım"
            onPress={() => router.navigate('/appointments')}
          />
        </EmptyState>
      )}

      {sessions?.map((session) => (
        <SessionRow key={session.id} session={session} />
      ))}
    </StackScreen>
  );
}

function SessionRow({ session }: { session: SessionDto }) {
  const chip =
    session.status === 'active' ? (
      <Chip tone="accent" icon="bolt" label="Şarj ediliyor" />
    ) : session.paymentStatus === 'awaitingPayment' ? (
      <Chip tone="accent" icon="credit_card" label="Ödeme bekliyor" />
    ) : session.paymentStatus === 'failed' ? (
      <Chip icon="cancel" label="Ödenmedi" />
    ) : session.paymentStatus === 'pending' ? (
      <Chip icon="schedule" label="İşleniyor" />
    ) : null;

  return (
    <Pressable
      role="button"
      aria-label={`${session.stationName}, ${formatDateTime(Date.parse(session.startedAt))}`}
      onPress={() => router.push(chargingHref(session.id))}
      style={({ pressed }) => pressed && styles.pressed}>
      <Card style={styles.card}>
        <IconTile
          icon="bolt"
          size={44}
          iconSize={20}
          themeColor={session.paymentStatus === 'failed' ? 'danger' : 'primary'}
        />
        <View style={styles.grow}>
          <ThemedText type="titleMd" numberOfLines={1}>
            {session.stationName}
          </ThemedText>
          <ThemedText type="bodySm" themeColor="onSurfaceVariant">
            {formatDateTime(Date.parse(session.startedAt))} · {SOCKET_LABELS[session.connectorType]}
          </ThemedText>
          <ThemedText type="bodySm" themeColor="onSurfaceVariant">
            {formatKwh(session.energyKwh)} kWh
            {session.discountAmount > 0 ? ` · ${formatMoney(session.discountAmount)} ₺ indirim` : ''}
          </ThemedText>
          {chip && <View style={styles.chip}>{chip}</View>}
        </View>
        <ThemedText type="titleMd" style={styles.amount}>
          {formatMoney(session.amount)} ₺
        </ThemedText>
      </Card>
    </Pressable>
  );
}

const styles = StyleSheet.create({
  loading: {
    marginTop: 48,
  },
  card: {
    flexDirection: 'row',
    alignItems: 'flex-start',
    gap: 12,
  },
  grow: {
    flex: 1,
    gap: 2,
  },
  chip: {
    flexDirection: 'row',
    marginTop: 4,
  },
  amount: {
    fontVariant: ['tabular-nums'],
  },
  pressed: {
    opacity: 0.7,
  },
});
