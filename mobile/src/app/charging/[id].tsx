import { router, useLocalSearchParams } from 'expo-router';
import { useState } from 'react';
import { ActivityIndicator, StyleSheet, View } from 'react-native';

import { ActionSheet } from '@/components/action-sheet';
import { Button } from '@/components/button';
import { Card } from '@/components/card';
import { EmptyState } from '@/components/empty-state';
import { Icon, type IconName } from '@/components/icon';
import { Divider } from '@/components/list-row';
import { OptionRow } from '@/components/option-row';
import { StackScreen } from '@/components/stack-screen';
import { ThemedText } from '@/components/themed-text';
import { formatElapsed, formatKwh } from '@/constants/charging';
import { formatDateTime, formatTime } from '@/constants/format';
import { formatMoney, SOCKET_CURRENT, SOCKET_LABELS } from '@/constants/stations';
import type { ThemeColor } from '@/constants/theme';
import { useAccount } from '@/hooks/use-account';
import { useAppointments } from '@/hooks/use-appointments';
import { useCharging, useLiveSession } from '@/hooks/use-charging';
import { useResource } from '@/hooks/use-resource';
import { useTheme } from '@/hooks/use-theme';
import { useToast } from '@/hooks/use-toast';
import { errorMessage, get } from '@/lib/api/client';
import type { SessionDto } from '@/lib/api/types';

/** A running session live, or the summary of a finished one, with a retry when payment failed. */
export default function ChargingScreen() {
  const { id } = useLocalSearchParams<{ id: string }>();
  const sessionId = Number(id);
  const { active } = useCharging();
  const isLive = active?.id === sessionId;
  // Read again when the session stops, whether here or by the server (battery full).
  const resource = useResource(
    Number.isInteger(sessionId) ? `session:${sessionId}:${isLive ? 'live' : 'done'}` : null,
    () => get<SessionDto>(`/api/sessions/${sessionId}`),
  );
  // A stop or a payment returns the new state; it is shown until the next read.
  const [latest, setLatest] = useState<SessionDto | null>(null);

  const fetched = resource.data ?? null;
  const session =
    (isLive ? active : null) ??
    (latest && latest.id === sessionId && (!fetched || latest.status === 'completed') ? latest : null) ??
    fetched;

  if (!session) {
    return (
      <StackScreen title="Şarj" backHref="/appointments" hideChargingBanner>
        {resource.error ? (
          <EmptyState icon="ev_station" title="Şarj bilgisi yüklenemedi" message={resource.error}>
            <Button variant="tonal" label="Tekrar dene" onPress={resource.reload} />
          </EmptyState>
        ) : (
          <ActivityIndicator style={styles.loading} />
        )}
      </StackScreen>
    );
  }

  return session.status === 'active' ? (
    <LiveView session={session} onStopped={setLatest} />
  ) : (
    <SummaryView
      session={session}
      onPaid={setLatest}
      onRefresh={async () => {
        // A fresh read is newer than what the last stop or payment returned.
        setLatest(null);
        await resource.reload();
      }}
    />
  );
}

function LiveView({
  session,
  onStopped,
}: {
  session: SessionDto;
  onStopped: (session: SessionDto) => void;
}) {
  const theme = useTheme();
  const showToast = useToast();
  const { stop } = useCharging();
  const live = useLiveSession(session);
  const [confirm, setConfirm] = useState(false);
  const [stopping, setStopping] = useState(false);
  const fullAt = session.estimatedFullAt ? new Date(session.estimatedFullAt) : null;

  const stopCharging = async () => {
    setStopping(true);
    try {
      // The screen turns into the payment step for the stopped session.
      onStopped(await stop(session.id));
      showToast('Şarj durduruldu', { tone: 'success' });
    } catch (e) {
      showToast(errorMessage(e), { tone: 'warning' });
    } finally {
      setStopping(false);
    }
  };

  return (
    <StackScreen
      title="Şarj Ediliyor"
      backHref="/appointments"
      hideChargingBanner
      footer={
        <Button
          variant="danger"
          label={stopping ? 'Durduruluyor…' : 'Şarjı durdur'}
          icon="power"
          disabled={stopping}
          onPress={() => setConfirm(true)}
          style={styles.grow}
        />
      }>
      <View style={styles.hero}>
        <View style={[styles.ring, { borderColor: theme.primary }]}>
          <Icon name="bolt" size={28} color={theme.primary} />
          <ThemedText type="displayLg" style={styles.tabular}>
            {formatKwh(live.energyKwh)}
          </ThemedText>
          <ThemedText themeColor="onSurfaceVariant">kWh</ThemedText>
        </View>
        <ThemedText type="headlineMd" style={styles.tabular}>
          {formatMoney(live.amount)} ₺
        </ThemedText>
        <ThemedText themeColor="onSurfaceVariant">
          {session.stationName} · {SOCKET_LABELS[session.connectorType]}
        </ThemedText>
      </View>

      <Card style={styles.stats}>
        <Stat value={formatElapsed(live.elapsedMs)} label="Süre" />
        <View style={[styles.statDivider, { backgroundColor: theme.outlineVariant }]} />
        <Stat value={`${session.powerKw} kW`} label="Güç" />
        <View style={[styles.statDivider, { backgroundColor: theme.outlineVariant }]} />
        <Stat value={fullAt ? formatTime(fullAt) : '–'} label="Tahmini dolum" />
      </Card>

      <Card style={styles.details}>
        <Row label="Araç" value={session.vehicleName} />
        <Divider />
        <Row label="Birim fiyat" value={`${formatMoney(session.pricePerKwh)} ₺/kWh`} />
        <Divider />
        <Row label="Başlangıç" value={formatDateTime(Date.parse(session.startedAt))} />
      </Card>

      <View style={styles.note}>
        <Icon name="lock" size={16} color={theme.onSurfaceVariant} />
        <ThemedText type="bodySm" themeColor="onSurfaceVariant" style={styles.grow}>
          Kartınızda en fazla {formatMoney(session.holdAmount)} ₺ bloke edildi. Şarj bitince ödemeyi
          dilediğiniz kartla yaparsınız; {PAYMENT_WINDOW_MINUTES} dakika içinde ödenmezse kullandığınız
          tutar bu karttan çekilir. Batarya dolunca şarj kendiliğinden durur.
        </ThemedText>
      </View>

      <ActionSheet
        visible={confirm}
        title="Şarj durdurulsun mu?"
        message={`${formatKwh(live.energyKwh)} kWh · yaklaşık ${formatMoney(live.amount)} ₺. Ardından ödeme için kartınızı seçersiniz.`}
        actions={[
          { label: 'Şarjı durdur', icon: 'power', destructive: true, onPress: stopCharging },
        ]}
        onClose={() => setConfirm(false)}
      />
    </StackScreen>
  );
}

/** Booking:PaymentWindowMinutes on the server: unpaid this long, the amount is taken from the hold. */
const PAYMENT_WINDOW_MINUTES = 30;

const PAYMENT: Record<
  SessionDto['paymentStatus'],
  { icon: IconName; title: string; color: ThemeColor }
> = {
  awaitingPayment: { icon: 'credit_card', title: 'Şarj tamamlandı', color: 'primary' },
  paid: { icon: 'check_circle', title: 'Ödeme alındı', color: 'success' },
  pending: { icon: 'schedule', title: 'Ödeme işleniyor', color: 'onSurfaceVariant' },
  failed: { icon: 'cancel', title: 'Ödeme alınamadı', color: 'danger' },
};

function SummaryView({
  session,
  onPaid,
  onRefresh,
}: {
  session: SessionDto;
  onPaid: (session: SessionDto) => void;
  onRefresh: () => Promise<void>;
}) {
  const theme = useTheme();
  const showToast = useToast();
  const { pay } = useCharging();
  const { cards, defaultCardId } = useAccount();
  const { reload: reloadAppointments } = useAppointments();
  const [cardId, setCardId] = useState<number | null>(null);
  const [paying, setPaying] = useState(false);
  const status = PAYMENT[session.paymentStatus];
  const unpaid = session.paymentStatus === 'awaitingPayment' || session.paymentStatus === 'failed';
  const gross = session.amount + session.discountAmount;
  const elapsed =
    session.endedAt !== null ? Date.parse(session.endedAt) - Date.parse(session.startedAt) : 0;
  const chosenCard = cardId ?? defaultCardId;

  const payNow = async () => {
    setPaying(true);
    try {
      const paid = await pay(session.id, chosenCard ?? undefined);
      onPaid(paid);
      showToast(paid.paymentStatus === 'paid' ? 'Ödeme alındı' : 'Ödeme alınamadı', {
        tone: paid.paymentStatus === 'paid' ? 'success' : 'warning',
      });
    } catch (e) {
      showToast(errorMessage(e), { tone: 'warning' });
    } finally {
      setPaying(false);
    }
  };

  const done = () => {
    reloadAppointments();
    router.dismissTo('/appointments');
  };

  return (
    <StackScreen
      title={unpaid ? 'Ödeme' : 'Şarj Özeti'}
      backHref="/appointments"
      hideChargingBanner
      footer={
        unpaid ? (
          <Button
            label={paying ? 'Ödeniyor…' : `${formatMoney(session.amount)} ₺ öde`}
            icon="credit_card"
            disabled={paying || chosenCard === null}
            onPress={payNow}
            style={styles.grow}
          />
        ) : (
          <Button label="Tamam" icon="check" onPress={done} style={styles.grow} />
        )
      }>
      <View style={styles.hero}>
        <Icon name={status.icon} size={48} color={theme[status.color]} />
        <ThemedText type="headlineMd">{status.title}</ThemedText>
        <ThemedText type="displayLg" style={styles.tabular}>
          {formatMoney(session.amount)} ₺
        </ThemedText>
        <ThemedText themeColor="onSurfaceVariant">
          {formatDateTime(Date.parse(session.startedAt))}
        </ThemedText>
      </View>

      <Card style={styles.details}>
        <Row label="İstasyon" value={session.stationName} />
        <Divider />
        <Row
          label="Soket"
          value={`${SOCKET_LABELS[session.connectorType]} · ${SOCKET_CURRENT[session.connectorType]} · ${session.powerKw} kW`}
        />
        <Divider />
        <Row label="Araç" value={session.vehicleName} />
        <Divider />
        <Row label="Süre" value={formatElapsed(elapsed)} />
        <Divider />
        <Row label="Enerji" value={`${formatKwh(session.energyKwh)} kWh`} />
        <Divider />
        <Row label="Birim fiyat" value={`${formatMoney(session.pricePerKwh)} ₺/kWh`} />
        <Divider />
        <Row label="Tutar" value={`${formatMoney(gross)} ₺`} />
        {session.discountAmount > 0 && (
          <>
            <Divider />
            <Row
              label={`Kampanya${session.campaignCode ? ` (${session.campaignCode})` : ''}`}
              value={`−${formatMoney(session.discountAmount)} ₺`}
              color="success"
            />
          </>
        )}
        <Divider />
        <Row
          label={unpaid ? 'Ödenecek' : 'Ödenen'}
          value={`${formatMoney(session.amount)} ₺`}
          strong
        />
      </Card>

      {session.paymentStatus === 'pending' && (
        <Card style={styles.details}>
          <ThemedText type="bodySm" themeColor="onSurfaceVariant">
            Ödeme birkaç dakika içinde kartınızdan alınır.
          </ThemedText>
          <Button size="sm" variant="tonal" label="Yenile" icon="history" onPress={onRefresh} />
        </Card>
      )}

      {unpaid && (
        <Card style={styles.details}>
          <ThemedText type="titleMd">Hangi kartla ödensin?</ThemedText>
          {session.paymentStatus === 'failed' && (
            <ThemedText type="bodySm" themeColor="danger">
              Seçtiğiniz karttan ödeme alınamadı. Başka bir kart deneyin.
            </ThemedText>
          )}
          {cards.map((card) => (
            <OptionRow
              key={card.id}
              kind="radio"
              label={`${card.brand} •••• ${card.last4}`}
              selected={card.id === chosenCard}
              onPress={() => setCardId(card.id)}
            />
          ))}
          <Button
            size="sm"
            variant="outline"
            label="Yeni kart ekle"
            icon="add"
            onPress={() => router.push('/payment-methods')}
          />
          {session.paymentStatus === 'awaitingPayment' && (
            <ThemedText type="bodySm" themeColor="onSurfaceVariant">
              {PAYMENT_WINDOW_MINUTES} dakika içinde ödemezseniz tutar, şarjın başında bloke edilen
              karttan otomatik çekilir.
            </ThemedText>
          )}
        </Card>
      )}
    </StackScreen>
  );
}

function Stat({ value, label }: { value: string; label: string }) {
  return (
    <View style={styles.stat}>
      <ThemedText type="titleLg" style={styles.tabular}>
        {value}
      </ThemedText>
      <ThemedText type="bodySm" themeColor="onSurfaceVariant">
        {label}
      </ThemedText>
    </View>
  );
}

function Row({
  label,
  value,
  color,
  strong,
}: {
  label: string;
  value: string;
  color?: ThemeColor;
  strong?: boolean;
}) {
  return (
    <View style={styles.row}>
      <ThemedText themeColor="onSurfaceVariant">{label}</ThemedText>
      <ThemedText
        type={strong ? 'titleMd' : 'bodyMd'}
        themeColor={color ?? 'onSurface'}
        numberOfLines={1}
        style={styles.rowValue}>
        {value}
      </ThemedText>
    </View>
  );
}

const styles = StyleSheet.create({
  grow: {
    flex: 1,
  },
  loading: {
    marginTop: 48,
  },
  hero: {
    alignItems: 'center',
    gap: 6,
    paddingVertical: 8,
  },
  ring: {
    width: 180,
    height: 180,
    alignItems: 'center',
    justifyContent: 'center',
    borderWidth: 6,
    borderRadius: 90,
    marginBottom: 8,
  },
  tabular: {
    fontVariant: ['tabular-nums'],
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
  details: {
    gap: 10,
  },
  row: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    gap: 12,
  },
  rowValue: {
    flexShrink: 1,
    textAlign: 'right',
    fontVariant: ['tabular-nums'],
  },
  note: {
    flexDirection: 'row',
    alignItems: 'flex-start',
    gap: 8,
  },
});
