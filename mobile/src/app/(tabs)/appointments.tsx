import { router } from 'expo-router';
import { useState } from 'react';
import { Pressable, StyleSheet, View } from 'react-native';

import { ActionSheet } from '@/components/action-sheet';
import { Button } from '@/components/button';
import { Card } from '@/components/card';
import { EmptyState } from '@/components/empty-state';
import { IconButton } from '@/components/icon-button';
import { SegmentedControl } from '@/components/segmented-control';
import { TabScreen } from '@/components/tab-screen';
import { ThemedText } from '@/components/themed-text';
import { formatDateTime, formatTime, formatWeekday } from '@/constants/format';
import { SOCKET_LABELS } from '@/constants/stations';
import { chargingHref } from '@/constants/charging';
import { stationHref, bookHref, directionsHref } from '@/constants/routes';
import { Radius } from '@/constants/theme';
import {
  arrivalWindow,
  canStartCharging,
  isUpcoming,
  useAppointments,
  type Appointment,
} from '@/hooks/use-appointments';
import { useAccount } from '@/hooks/use-account';
import { useCharging } from '@/hooks/use-charging';
import { useNow } from '@/hooks/use-now';
import { useVehicles } from '@/hooks/use-vehicles';
import { useStations } from '@/hooks/use-stations';
import { useTheme } from '@/hooks/use-theme';
import { useToast } from '@/hooks/use-toast';
import { errorMessage } from '@/lib/api/client';

const TABS = [
  { value: 'upcoming', label: 'Yaklaşan', emptyTitle: 'Henüz aktif randevunuz yok' },
  { value: 'past', label: 'Geçmiş', emptyTitle: 'Geçmiş randevu yok' },
] as const;

export default function AppointmentsScreen() {
  const theme = useTheme();
  const { appointments, cancelAppointment, loading, error, reload } = useAppointments();
  const showToast = useToast();
  const [tabId, setTabId] = useState<(typeof TABS)[number]['value']>('upcoming');
  const activeTab = TABS.find((tab) => tab.value === tabId) ?? TABS[0];
  const [cancelling, setCancelling] = useState<Appointment | null>(null);
  const [starting, setStarting] = useState<Appointment | null>(null);
  const [startingId, setStartingId] = useState<number | null>(null);
  const { active, start } = useCharging();
  const { defaultVehicleId } = useVehicles();
  const { defaultCardId } = useAccount();
  // Re-evaluated every half minute, so "Şarjı başlat" appears on time.
  const now = useNow(30_000);

  const startCharging = async (appointment: Appointment) => {
    const vehicleId = appointment.vehicleId ?? defaultVehicleId;
    if (vehicleId === null) {
      showToast('Şarj için bir araç ekleyin.', { tone: 'warning' });
      return;
    }
    setStartingId(appointment.id);
    try {
      const session = await start({
        connectorId: appointment.connectorId,
        vehicleId,
        cardId: defaultCardId ?? undefined,
      });
      reload();
      router.push(chargingHref(session.id));
    } catch (e) {
      showToast(errorMessage(e), { tone: 'warning' });
    } finally {
      setStartingId(null);
    }
  };

  const upcoming = tabId === 'upcoming';
  const shown = appointments
    .filter((a) => isUpcoming(a) === upcoming)
    // Soonest first for upcoming, most recent first for past.
    .sort((a, b) => (upcoming ? a.start - b.start : b.start - a.start));

  return (
    <TabScreen
      title="Randevular"
      action={
        <IconButton
          variant="plain"
          icon="add"
          color={theme.primary}
          label="Yeni randevu"
          onPress={() => router.navigate('/stations')}
        />
      }>
      <SegmentedControl options={TABS} value={tabId} onChange={setTabId} />

      {shown.map((appointment) => (
        <AppointmentCard
          key={appointment.id}
          appointment={appointment}
          now={now}
          startable={!active && canStartCharging(appointment, now)}
          starting={startingId === appointment.id}
          onStart={() => setStarting(appointment)}
          onCancel={() => setCancelling(appointment)}
        />
      ))}

      {shown.length === 0 && error && (
        <EmptyState icon="calendar_month" title="Randevular yüklenemedi" message={error}>
          <Button variant="tonal" label="Tekrar dene" onPress={reload} />
        </EmptyState>
      )}

      {shown.length === 0 && !error && !loading && (
        <EmptyState
          icon="calendar_month"
          title={activeTab.emptyTitle}
          message="Bir istasyon seçip uygun saate randevu alabilirsiniz.">
          <Button
            variant="tonal"
            label="İstasyon bul"
            onPress={() => router.navigate('/stations')}
          />
        </EmptyState>
      )}

      <ActionSheet
        visible={cancelling !== null}
        title="Randevu iptal edilsin mi?"
        message={
          cancelling
            ? `${formatDateTime(cancelling.start)}\n${
                cancelling.refundableIfCancelled
                  ? `${cancelling.reservationFee} ₺ rezervasyon ücreti kartınıza iade edilir.`
                  : 'Başlangıca 1 saatten az kaldığı için rezervasyon ücreti iade edilmez.'
              }`
            : undefined
        }
        actions={[
          {
            label: 'Randevuyu iptal et',
            icon: 'cancel',
            destructive: true,
            onPress: () => {
              if (!cancelling) return;
              cancelAppointment(cancelling.id).then(
                (refunded) =>
                  showToast(
                    refunded ? 'Randevunuz iptal edildi, ücret iade edildi' : 'Randevunuz iptal edildi',
                    { tone: 'warning' },
                  ),
                (e) => showToast(errorMessage(e), { tone: 'warning' }),
              );
            },
          },
        ]}
        onClose={() => setCancelling(null)}
      />

      <ActionSheet
        visible={starting !== null}
        title="Şarj başlatılsın mı?"
        message={
          starting
            ? `${starting.stationName} · ${SOCKET_LABELS[starting.socket]} · ${starting.vehicleName}\nAracınızın batarya kapasitesi kadar tutar varsayılan kartınızda bloke edilir; şarj bitince yalnızca kullandığınız tutar çekilir.`
            : undefined
        }
        actions={[
          {
            label: 'Şarjı başlat',
            icon: 'bolt',
            onPress: () => starting && startCharging(starting),
          },
        ]}
        onClose={() => setStarting(null)}
      />
    </TabScreen>
  );
}

type AppointmentCardProps = {
  appointment: Appointment;
  now: number;
  /** Charging can start from this appointment now. */
  startable: boolean;
  starting: boolean;
  onStart: () => void;
  onCancel: () => void;
};

const MONTHS = ['OCA', 'ŞUB', 'MAR', 'NİS', 'MAY', 'HAZ', 'TEM', 'AĞU', 'EYL', 'EKİ', 'KAS', 'ARA'];

function AppointmentCard({
  appointment,
  now,
  startable,
  starting,
  onStart,
  onCancel,
}: AppointmentCardProps) {
  const theme = useTheme();
  const station = useStations().getStation(appointment.stationId);
  const upcoming = isUpcoming(appointment);
  const date = new Date(appointment.start);
  const end = new Date(appointment.start + appointment.duration * 60_000);
  // Shown until the last moment charging can still start.
  const arrivalTimes = arrivalWindow(appointment.start);
  const arrival = appointment.status === 'confirmed' && now < arrivalTimes.until ? arrivalTimes : null;
  const status =
    appointment.status === 'cancelled'
      ? { label: 'İptal edildi', color: 'onSurfaceVariant' as const }
      : appointment.status === 'noShow'
        ? { label: 'Gelinmedi', color: 'danger' as const }
        : upcoming
          ? { label: 'Onaylandı', color: 'success' as const }
          : { label: 'Tamamlandı', color: 'onSurfaceVariant' as const };

  return (
    <Card style={styles.card}>
      <Pressable
        role="button"
        aria-label={`${appointment.stationName}, ${formatDateTime(appointment.start)}`}
        onPress={() => router.push(stationHref(appointment.stationId))}
        style={({ pressed }) => [styles.cardHeader, pressed && styles.pressed]}>
        {/* Calendar-style date, the first thing scanned in a list of bookings. */}
        <View style={[styles.date, { backgroundColor: theme.fill }]}>
          <ThemedText type="bodySm" themeColor="primary" style={styles.month}>
            {MONTHS[date.getMonth()]}
          </ThemedText>
          <ThemedText type="headlineMd" style={styles.day}>
            {date.getDate()}
          </ThemedText>
        </View>
        <View style={styles.grow}>
          <ThemedText type="titleMd" numberOfLines={1}>
            {appointment.stationName}
          </ThemedText>
          <ThemedText themeColor="onSurfaceVariant">
            {formatWeekday(date)} · {formatTime(date)}–{formatTime(end)}
          </ThemedText>
          {arrival && (
            <ThemedText type="bodySm" themeColor="primary">
              Varış: {formatTime(new Date(arrival.from))}–{formatTime(new Date(arrival.until))}
            </ThemedText>
          )}
          <ThemedText type="bodySm" themeColor="onSurfaceVariant" numberOfLines={1}>
            {appointment.vehicleName} · {SOCKET_LABELS[appointment.socket]} · {appointment.powerKw} kW
          </ThemedText>
        </View>
        <ThemedText type="labelMd" themeColor={status.color}>
          {status.label}
        </ThemedText>
      </Pressable>

      {startable && (
        <Button
          label={starting ? 'Başlatılıyor…' : 'Şarjı başlat'}
          icon="bolt"
          disabled={starting}
          onPress={onStart}
        />
      )}

      <View style={styles.actions}>
        {upcoming ? (
          <>
            <Button
              size="sm"
              variant="tonal"
              label="Yol tarifi"
              icon="directions"
              onPress={() => station && router.push(directionsHref(station.id))}
              disabled={!station}
              style={styles.grow}
            />
            <Button
              size="sm"
              variant="outline"
              label="İptal et"
              onPress={onCancel}
              style={styles.grow}
            />
          </>
        ) : (
          <Button
            size="sm"
            variant="tonal"
            label="Tekrar randevu al"
            onPress={() => router.push(bookHref(appointment.stationId))}
            style={styles.grow}
          />
        )}
      </View>
    </Card>
  );
}

const styles = StyleSheet.create({
  card: {
    gap: 14,
  },
  cardHeader: {
    flexDirection: 'row',
    alignItems: 'flex-start',
    gap: 14,
  },
  date: {
    width: 52,
    alignItems: 'center',
    paddingVertical: 6,
    borderRadius: Radius.md,
  },
  month: {
    fontFamily: 'Lato_700Bold',
    letterSpacing: 0.5,
  },
  day: {
    lineHeight: 24,
  },
  grow: {
    flex: 1,
  },
  pressed: {
    opacity: 0.6,
  },
  actions: {
    flexDirection: 'row',
    gap: 8,
  },
});
