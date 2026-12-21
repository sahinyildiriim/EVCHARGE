import { router, useLocalSearchParams } from 'expo-router';
import { useState, type ReactNode } from 'react';
import { ActivityIndicator, Pressable, ScrollView, StyleSheet, View } from 'react-native';

import { Button } from '@/components/button';
import { Card } from '@/components/card';
import { EmptyState } from '@/components/empty-state';
import { IconTile } from '@/components/icon-tile';
import { OptionRow } from '@/components/option-row';
import { StackScreen } from '@/components/stack-screen';
import { ThemedText } from '@/components/themed-text';
import {
  formatDateTime,
  formatDay,
  formatIsoDate,
  formatTime,
  formatWeekday,
  startOfDay,
} from '@/constants/format';
import { formatMoney, SOCKET_CURRENT, SOCKET_LABELS, stationPrice } from '@/constants/stations';
import { stationHref } from '@/constants/routes';
import { useAccount } from '@/hooks/use-account';
import { arrivalWindow, useAppointments } from '@/hooks/use-appointments';
import { useResource } from '@/hooks/use-resource';
import { useStationDetail } from '@/hooks/use-stations';
import { useTheme } from '@/hooks/use-theme';
import { useToast } from '@/hooks/use-toast';
import { useVehicles } from '@/hooks/use-vehicles';
import { errorMessage, get, query } from '@/lib/api/client';
import type { BusyInterval, StationSchedule } from '@/lib/api/types';

/** Bookings open up to a week ahead (Booking:MaxAdvanceDays on the server). */
const DAYS = Array.from({ length: 7 }, (_, offset) => startOfDay(offset));
/** Stations are open around the clock, so every hour of the day can be booked. */
const HOURS = Array.from({ length: 24 }, (_, i) => i);
/** Starts are multiples of Booking:SlotMinutes (15) on the server. */
const MINUTES = [0, 15, 30, 45];
const DURATIONS = [30, 45, 60, 90];
/** Booking:ReservationFee on the server. */
const RESERVATION_FEE = 25;

const overlaps = (busy: BusyInterval[], from: number, to: number) =>
  busy.some((b) => Date.parse(b.from) < to && from < Date.parse(b.to));

/** When each socket is taken on one day, from the API. */
function useSchedule(stationId: number, day: Date) {
  const date = formatIsoDate(day);
  const { data, error } = useResource(`${stationId}:${date}`, () =>
    get<StationSchedule>(`/api/stations/${stationId}/schedule${query({ date })}`),
  );
  return { schedule: data ?? null, error };
}

export default function BookScreen() {
  const { id } = useLocalSearchParams<{ id: string }>();
  const stationId = Number(id);
  const { station, loading, error } = useStationDetail(stationId);
  const { vehicles, defaultVehicleId } = useVehicles();
  const { cards, defaultCardId } = useAccount();
  const { addAppointment } = useAppointments();
  const showToast = useToast();
  const theme = useTheme();

  const [dayIndex, setDayIndex] = useState(0);
  const [hour, setHour] = useState<number | null>(null);
  const [minute, setMinute] = useState<number | null>(null);
  const [connectorId, setConnectorId] = useState<number | null>(null);
  const [vehicleId, setVehicleId] = useState(defaultVehicleId);
  const [duration, setDuration] = useState(45);
  const [busy, setBusy] = useState(false);
  // When the screen opened; slots before it count as past.
  const [now] = useState(Date.now);
  const day = DAYS[dayIndex];
  const { schedule, error: scheduleError } = useSchedule(stationId, day);
  // A late booking runs past midnight, into the next day's bookings.
  const nextDay = new Date(day);
  nextDay.setDate(nextDay.getDate() + 1);
  const { schedule: nextSchedule } = useSchedule(stationId, nextDay);

  if (!station) {
    return (
      <StackScreen title="Randevu Al" backHref="/stations">
        {loading ? (
          <ActivityIndicator style={styles.loading} />
        ) : (
          <EmptyState
            icon="ev_station"
            title={error ? 'İstasyon yüklenemedi' : 'İstasyon bulunamadı'}
            message={error ?? 'Başka bir istasyon seçin.'}
          />
        )}
      </StackScreen>
    );
  }

  const vehicle = vehicles.find((v) => v.id === (vehicleId ?? defaultVehicleId));
  const bookable = station.connectors.filter((c) => c.status === 'available');
  // The vehicle's own socket types first, so the usual pick is already selected.
  const fitting = bookable.filter((c) => !vehicle || vehicle.connectorTypes.includes(c.type));
  const connector =
    bookable.find((c) => c.id === connectorId) ?? fitting[0] ?? bookable[0] ?? undefined;
  const busyOn = (s: StationSchedule | null) =>
    s?.connectors.find((c) => c.connectorId === connector?.id)?.busy ?? [];
  const busyTimes = [...busyOn(schedule), ...busyOn(nextSchedule)];

  const slotStart = (h: number, m: number) => {
    const start = new Date(day);
    start.setHours(h, m);
    return start.getTime();
  };
  const isTaken = (h: number, m: number) => {
    const start = slotStart(h, m);
    return start <= now || overlaps(busyTimes, start, start + duration * 60_000);
  };
  const hourFull = (h: number) => MINUTES.every((m) => isTaken(h, m));
  // A slot picked before the socket or the length changed may no longer be free.
  const chosenStart =
    hour !== null && minute !== null && schedule && !isTaken(hour, minute)
      ? slotStart(hour, minute)
      : null;
  const arrival = chosenStart === null ? null : arrivalWindow(chosenStart);
  const card = cards.find((c) => c.id === defaultCardId);
  const ready =
    chosenStart !== null && connector !== undefined && vehicle !== undefined && card !== undefined;

  const pickHour = (h: number) => {
    setHour(h);
    // The first free quarter, so one tap is enough for the usual case.
    setMinute(MINUTES.find((m) => !isTaken(h, m)) ?? null);
  };

  // Energy the socket can deliver in the booked time, capped by the battery.
  const kwh =
    connector &&
    Math.round(
      Math.min((connector.powerKw * duration) / 60, vehicle?.capacityKwh ?? Number.POSITIVE_INFINITY),
    );
  const cost = connector && kwh ? Math.round(kwh * connector.pricePerKwh) : null;

  const confirm = async () => {
    if (!ready || busy) return;
    setBusy(true);
    try {
      const start = chosenStart;
      await addAppointment({
        connectorId: connector.id,
        vehicleId: vehicle.id,
        startsAt: new Date(start).toISOString(),
        durationMinutes: duration,
        cardId: card.id,
      });
      showToast(`Randevunuz oluşturuldu · ${formatDateTime(start)}`);
      router.dismissTo('/appointments');
    } catch (e) {
      showToast(errorMessage(e), { tone: 'warning' });
      setBusy(false);
    }
  };

  return (
    <StackScreen
      title="Randevu Al"
      backHref={stationHref(station.id)}
      footer={
        <View style={styles.footer}>
          <View style={styles.total}>
            <ThemedText type="bodySm" themeColor="onSurfaceVariant">
              Tahmini {kwh ?? '–'} kWh
            </ThemedText>
            <ThemedText type="titleLg" themeColor="onSurface">
              {cost === null ? '–' : `~${cost} ₺`}
            </ThemedText>
          </View>
          <Button
            label={busy ? 'Onaylanıyor…' : 'Onayla'}
            icon="check"
            disabled={!ready || busy}
            onPress={confirm}
            style={styles.grow}
          />
        </View>
      }>
      <Card style={styles.station}>
        <IconTile icon="bolt" size={44} iconSize={20} />
        <View style={styles.grow}>
          <ThemedText type="titleMd" themeColor="onSurface">
            {station.name}
          </ThemedText>
          <ThemedText type="bodySm" themeColor="onSurfaceVariant">
            {[station.distance, stationPrice(station)].filter(Boolean).join(' · ')}
          </ThemedText>
        </View>
      </Card>

      <Section title="Tarih">
        <ScrollView
          horizontal
          showsHorizontalScrollIndicator={false}
          contentContainerStyle={styles.days}>
          {DAYS.map((date, index) => (
            <Choice
              key={date.getTime()}
              selected={index === dayIndex}
              onPress={() => {
                setDayIndex(index);
                setHour(null);
                setMinute(null);
              }}
              style={styles.day}>
              <ThemedText
                type="bodySm"
                themeColor={index === dayIndex ? 'surfaceLowest' : 'onSurfaceVariant'}>
                {index === 0 ? 'Bugün' : formatWeekday(date)}
              </ThemedText>
              <ThemedText
                type="labelLg"
                themeColor={index === dayIndex ? 'surfaceLowest' : 'onSurface'}>
                {formatDay(date)}
              </ThemedText>
            </Choice>
          ))}
        </ScrollView>
      </Section>

      <Section title="Soket">
        {bookable.map((c) => (
          <OptionRow
            key={c.id}
            kind="radio"
            label={`${SOCKET_LABELS[c.type]} · ${SOCKET_CURRENT[c.type]} · ${c.powerKw} kW · ${formatMoney(c.pricePerKwh)} ₺/kWh`}
            selected={c.id === connector?.id}
            onPress={() => setConnectorId(c.id)}
          />
        ))}
        {bookable.length === 0 && (
          <ThemedText type="bodyMd" themeColor="onSurfaceVariant">
            Bu istasyonda şu an randevu alınabilecek soket yok.
          </ThemedText>
        )}
        {vehicle && connector && !vehicle.connectorTypes.includes(connector.type) && (
          <ThemedText type="bodySm" themeColor="danger">
            {vehicle.name} bu soketi desteklemiyor.
          </ThemedText>
        )}
      </Section>

      <Section title="Saat">
        {!schedule && !scheduleError && <ActivityIndicator />}
        {scheduleError && (
          <ThemedText type="bodySm" themeColor="danger">
            {scheduleError}
          </ThemedText>
        )}
        {schedule && (
          <View style={styles.hours}>
            {HOURS.map((h) => {
              const disabled = hourFull(h);
              const selected = h === hour;
              return (
                <Choice
                  key={h}
                  selected={selected}
                  disabled={disabled}
                  onPress={() => pickHour(h)}
                  style={styles.hour}>
                  <ThemedText
                    type="monoMd"
                    themeColor={selected ? 'surfaceLowest' : 'onSurface'}
                    style={disabled && styles.struck}>
                    {String(h).padStart(2, '0')}:00
                  </ThemedText>
                </Choice>
              );
            })}
          </View>
        )}
        {schedule && hour !== null && (
          <View style={styles.minutes}>
            {MINUTES.map((m) => {
              const disabled = isTaken(hour, m);
              const selected = m === minute && !disabled;
              return (
                <Choice
                  key={m}
                  selected={selected}
                  disabled={disabled}
                  onPress={() => setMinute(m)}
                  style={styles.minute}>
                  <ThemedText
                    type="monoMd"
                    themeColor={selected ? 'surfaceLowest' : 'onSurface'}
                    style={disabled && styles.struck}>
                    {formatTime(new Date(slotStart(hour, m)))}
                  </ThemedText>
                </Choice>
              );
            })}
          </View>
        )}
        <ThemedText type="bodySm" themeColor="onSurfaceVariant">
          Üstü çizili saatler dolu ya da geçmiş.
        </ThemedText>
        {arrival && chosenStart !== null && (
          <View style={[styles.window, { backgroundColor: theme.fill }]}>
            <ThemedText type="labelLg" themeColor="primary">
              Varış aralığı: {formatTime(new Date(Math.max(arrival.from, now)))} –{' '}
              {formatTime(new Date(arrival.until))}
            </ThemedText>
            <ThemedText type="bodySm" themeColor="onSurfaceVariant">
              Bu aralıkta istasyona gelip şarjı başlatabilirsiniz. Saat{' '}
              {formatTime(new Date(arrival.until))} itibarıyla başlatılmamış randevular düşer ve
              rezervasyon ücreti iade edilmez. Bitiş saati (
              {formatTime(new Date(chosenStart + duration * 60_000))}) değişmez; geç başlarsanız
              şarj süresi kısalır.
            </ThemedText>
          </View>
        )}
      </Section>

      <Section title="Araç">
        {vehicles.map((v) => (
          <OptionRow
            key={v.id}
            kind="radio"
            label={`${v.name} · ${v.batteryKwh} kWh`}
            selected={v.id === vehicle?.id}
            onPress={() => setVehicleId(v.id)}
          />
        ))}
        {vehicles.length === 0 && (
          <ThemedText type="bodyMd" themeColor="onSurfaceVariant">
            Randevu için önce bir araç ekleyin.
          </ThemedText>
        )}
        <Pressable role="button" onPress={() => router.push('/add-vehicle')} style={styles.link}>
          <ThemedText type="labelLg" themeColor="primary">
            + Yeni araç ekle
          </ThemedText>
        </Pressable>
      </Section>

      <Section title="Süre">
        <View style={styles.hours}>
          {DURATIONS.map((d) => (
            <Choice
              key={d}
              selected={d === duration}
              onPress={() => setDuration(d)}
              style={styles.duration}>
              <ThemedText
                type="labelLg"
                themeColor={d === duration ? 'surfaceLowest' : 'onSurface'}>
                {d} dk
              </ThemedText>
            </Choice>
          ))}
        </View>
      </Section>

      <Section title="Ödeme">
        {card ? (
          <ThemedText type="bodyMd" themeColor="onSurfaceVariant">
            {RESERVATION_FEE} ₺ rezervasyon ücreti {card.brand} •••• {card.last4} kartınızdan
            alınır.
          </ThemedText>
        ) : (
          <ThemedText type="bodyMd" themeColor="danger">
            Randevu için kayıtlı bir kartınız olmalı.
          </ThemedText>
        )}
        <Pressable
          role="button"
          onPress={() => router.push('/payment-methods')}
          style={styles.link}>
          <ThemedText type="labelLg" themeColor="primary">
            {card ? 'Kartı değiştir' : '+ Kart ekle'}
          </ThemedText>
        </Pressable>
      </Section>

      <ThemedText type="bodySm" themeColor="onSurfaceVariant" style={styles.note}>
        Randevunuzu başlangıçtan 1 saat öncesine kadar ücretsiz iptal edebilirsiniz.
        {'\n'}Şarj tutarı, şarj edilen gerçek enerjiye göre hesaplanır.
      </ThemedText>
    </StackScreen>
  );
}

function Section({ title, children }: { title: string; children: ReactNode }) {
  return (
    <Card style={styles.section}>
      <ThemedText type="titleMd" themeColor="onSurface">
        {title}
      </ThemedText>
      {children}
    </Card>
  );
}

type ChoiceProps = {
  selected: boolean;
  disabled?: boolean;
  onPress: () => void;
  style: object;
  children: ReactNode;
};

/** Selectable tile, filled in the brand colour when picked. */
function Choice({ selected, disabled, onPress, style, children }: ChoiceProps) {
  const theme = useTheme();

  return (
    <Pressable
      role="radio"
      aria-checked={selected}
      disabled={disabled}
      onPress={onPress}
      style={({ pressed }) => [
        styles.choice,
        style,
        selected
          ? { backgroundColor: theme.primary, borderColor: theme.primary }
          : { backgroundColor: theme.surfaceLow, borderColor: `${theme.outlineVariant}66` },
        disabled && styles.disabled,
        pressed && styles.pressed,
      ]}>
      {children}
    </Pressable>
  );
}

const styles = StyleSheet.create({
  grow: {
    flex: 1,
  },
  station: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 12,
  },
  section: {
    gap: 12,
  },
  days: {
    gap: 8,
  },
  choice: {
    alignItems: 'center',
    justifyContent: 'center',
    borderWidth: 1,
    borderRadius: 14,
  },
  day: {
    width: 68,
    paddingVertical: 10,
    gap: 2,
  },
  hours: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: 8,
  },
  hour: {
    width: 72,
    paddingVertical: 10,
  },
  minutes: {
    flexDirection: 'row',
    gap: 8,
  },
  minute: {
    flex: 1,
    paddingVertical: 10,
  },
  window: {
    gap: 4,
    padding: 12,
    borderRadius: 14,
  },
  duration: {
    paddingHorizontal: 16,
    paddingVertical: 10,
  },
  struck: {
    textDecorationLine: 'line-through',
  },
  disabled: {
    opacity: 0.4,
  },
  pressed: {
    opacity: 0.8,
  },
  link: {
    paddingVertical: 4,
  },
  note: {
    textAlign: 'center',
  },
  footer: {
    flex: 1,
    flexDirection: 'row',
    alignItems: 'center',
    gap: 16,
  },
  total: {
    gap: 2,
  },
  loading: {
    marginTop: 48,
  },
});
