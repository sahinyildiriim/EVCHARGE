import { router } from 'expo-router';
import { useRef, useState } from 'react';
import { StyleSheet, View, type TextInputInstance } from 'react-native';

import { Button } from '@/components/button';
import { Card } from '@/components/card';
import { IconTextField } from '@/components/icon-text-field';
import { OptionRow } from '@/components/option-row';
import { StackScreen } from '@/components/stack-screen';
import { ThemedText } from '@/components/themed-text';
import { SOCKET_CURRENT, SOCKET_LABELS, type Socket } from '@/constants/stations';
import { useToast } from '@/hooks/use-toast';
import { useVehicles } from '@/hooks/use-vehicles';
import { errorMessage } from '@/lib/api/client';

const SOCKETS: Socket[] = ['type2', 'ccs2', 'chademo'];

/** "88,5" → 88.5; empty or invalid → NaN. */
const parseNumber = (value: string) => (value.trim() ? Number(value.replace(',', '.')) : Number.NaN);

export default function AddVehicleScreen() {
  const showToast = useToast();
  const { addVehicle } = useVehicles();
  const modelRef = useRef<TextInputInstance>(null);
  const capacityRef = useRef<TextInputInstance>(null);
  const [brand, setBrand] = useState('');
  const [model, setModel] = useState('');
  const [capacity, setCapacity] = useState('');
  const [sockets, setSockets] = useState<Socket[]>(['type2', 'ccs2']);
  const [acKw, setAcKw] = useState('11');
  const [dcKw, setDcKw] = useState('');
  const [busy, setBusy] = useState(false);
  const [serverError, setServerError] = useState<string | null>(null);

  const capacityValue = parseNumber(capacity);
  const capacityError =
    capacity !== '' && !(capacityValue >= 5 && capacityValue <= 250)
      ? 'Kapasiteyi 5–250 kWh arasında girin, ör. 77.'
      : null;
  const hasAc = sockets.some((s) => SOCKET_CURRENT[s] === 'AC');
  const hasDc = sockets.some((s) => SOCKET_CURRENT[s] === 'DC');
  const acValue = parseNumber(acKw);
  const dcValue = parseNumber(dcKw);
  // Power is optional; when given it must be in the range the API accepts.
  const acError =
    hasAc && acKw !== '' && !(acValue >= 1 && acValue <= 43) ? 'AC gücü 1–43 kW olmalı.' : null;
  const dcError =
    hasDc && dcKw !== '' && !(dcValue >= 1 && dcValue <= 400) ? 'DC gücü 1–400 kW olmalı.' : null;
  const canSave =
    brand.trim() !== '' &&
    model.trim() !== '' &&
    capacityValue >= 5 &&
    capacityValue <= 250 &&
    sockets.length > 0 &&
    !acError &&
    !dcError;

  const toggleSocket = (socket: Socket) =>
    setSockets(
      sockets.includes(socket) ? sockets.filter((s) => s !== socket) : [...sockets, socket],
    );

  const handleSave = async () => {
    if (!canSave || busy) return;
    const name = `${brand.trim()} ${model.trim()}`;
    setBusy(true);
    setServerError(null);
    try {
      await addVehicle({
        name,
        batteryKwh: capacityValue,
        connectorTypes: SOCKETS.filter((s) => sockets.includes(s)),
        maxAcKw: hasAc && acKw !== '' ? acValue : null,
        maxDcKw: hasDc && dcKw !== '' ? dcValue : null,
      });
      showToast(`${name} garajınıza eklendi`);
      // Also works when the screen was opened directly and there is nothing to go back to.
      router.dismissTo('/vehicles');
    } catch (error) {
      setServerError(errorMessage(error));
      setBusy(false);
    }
  };

  return (
    <StackScreen
      title="Araç Ekle"
      backHref="/vehicles"
      footer={
        <Button
          label={busy ? 'Kaydediliyor…' : 'Aracı Kaydet'}
          icon="check"
          disabled={!canSave || busy}
          onPress={handleSave}
          style={styles.grow}
        />
      }>
      <View style={styles.heading}>
        <ThemedText type="headlineMd" role="heading">
          Garajınıza ekleyin
        </ThemedText>
        <ThemedText themeColor="onSurfaceVariant">
          Şarj süresi ve maliyet tahminlerini aracınıza göre hesaplarız.
        </ThemedText>
      </View>

      <IconTextField
        label="Marka"
        icon="directions_car"
        placeholder="ör. Togg"
        value={brand}
        onChangeText={setBrand}
        returnKeyType="next"
        submitBehavior="submit"
        onSubmitEditing={() => modelRef.current?.focus()}
      />
      <IconTextField
        ref={modelRef}
        label="Model"
        icon="speed"
        placeholder="ör. T10X V2 RWD"
        value={model}
        onChangeText={setModel}
        returnKeyType="next"
        submitBehavior="submit"
        onSubmitEditing={() => capacityRef.current?.focus()}
      />
      <IconTextField
        ref={capacityRef}
        label="Batarya kapasitesi (kWh)"
        icon="battery_charging_full"
        placeholder="ör. 88,5"
        value={capacity}
        onChangeText={setCapacity}
        error={capacityError}
        keyboardType="decimal-pad"
        onSubmitEditing={handleSave}
      />

      <Card style={styles.section}>
        <ThemedText type="titleMd">Soket tipleri</ThemedText>
        {SOCKETS.map((socket) => (
          <OptionRow
            key={socket}
            kind="checkbox"
            label={`${SOCKET_LABELS[socket]} · ${SOCKET_CURRENT[socket]}`}
            selected={sockets.includes(socket)}
            onPress={() => toggleSocket(socket)}
          />
        ))}
        {sockets.length === 0 && (
          <ThemedText type="bodySm" themeColor="danger">
            En az bir soket tipi seçin.
          </ThemedText>
        )}
      </Card>

      {hasAc && (
        <IconTextField
          label="En yüksek AC şarj gücü (kW)"
          icon="bolt"
          placeholder="ör. 11"
          value={acKw}
          onChangeText={setAcKw}
          error={acError}
          keyboardType="decimal-pad"
        />
      )}
      {hasDc && (
        <IconTextField
          label="En yüksek DC şarj gücü (kW)"
          icon="bolt"
          placeholder="ör. 150"
          value={dcKw}
          onChangeText={setDcKw}
          error={dcError}
          keyboardType="decimal-pad"
        />
      )}

      {serverError && (
        <ThemedText type="bodySm" themeColor="danger" role="alert">
          {serverError}
        </ThemedText>
      )}
    </StackScreen>
  );
}

const styles = StyleSheet.create({
  grow: {
    flex: 1,
  },
  heading: {
    gap: 4,
    marginBottom: 4,
  },
  section: {
    gap: 8,
  },
});
