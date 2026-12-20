import { router } from 'expo-router';
import { useState } from 'react';
import { StyleSheet, View } from 'react-native';

import { ActionSheet } from '@/components/action-sheet';
import { Button } from '@/components/button';
import { Card } from '@/components/card';
import { Chip } from '@/components/chip';
import { EmptyState } from '@/components/empty-state';
import { IconTile } from '@/components/icon-tile';
import { IconButton } from '@/components/icon-button';
import { TabScreen } from '@/components/tab-screen';
import { ThemedText } from '@/components/themed-text';
import { useTheme } from '@/hooks/use-theme';
import { useToast } from '@/hooks/use-toast';
import { useVehicles, type Vehicle } from '@/hooks/use-vehicles';
import { errorMessage } from '@/lib/api/client';

export default function VehiclesScreen() {
  const theme = useTheme();
  const { vehicles, defaultVehicleId, removeVehicle, setDefaultVehicle, loading, error, reload } =
    useVehicles();
  const fail = (e: unknown) => showToast(errorMessage(e), { tone: 'warning' });
  const showToast = useToast();
  // The vehicle whose menu is open, and the one waiting for delete confirmation.
  const [menuFor, setMenuFor] = useState<Vehicle | null>(null);
  const [deleting, setDeleting] = useState<Vehicle | null>(null);
  const openAddVehicle = () => router.push('/add-vehicle');

  return (
    <TabScreen
      title="Araçlar"
      subtitle={loading && vehicles.length === 0 ? 'Yükleniyor…' : `${vehicles.length} kayıtlı araç`}
      action={
        <IconButton
          variant="plain"
          icon="add"
          color={theme.primary}
          label="Araç ekle"
          onPress={openAddVehicle}
        />
      }>
      {vehicles.map((vehicle) => (
        <Card key={vehicle.id} style={styles.card}>
          <IconTile icon="directions_car" size={44} iconSize={22} />
          <View style={styles.details}>
            <View style={styles.nameRow}>
              <ThemedText type="titleMd" numberOfLines={1} style={styles.shrink}>
                {vehicle.name}
              </ThemedText>
              {vehicle.id === defaultVehicleId && <Chip tone="accent" label="Varsayılan" />}
            </View>
            <ThemedText themeColor="onSurfaceVariant">
              {vehicle.batteryKwh} kWh · {vehicle.connectors}
            </ThemedText>
            <ThemedText type="bodySm" themeColor="onSurfaceVariant">
              {vehicle.charging.join(' · ')}
            </ThemedText>
          </View>
          <IconButton
            variant="plain"
            icon="more_vert"
            color={theme.onSurfaceVariant}
            label={`${vehicle.name} seçenekleri`}
            onPress={() => setMenuFor(vehicle)}
          />
        </Card>
      ))}

      {error && vehicles.length === 0 && (
        <EmptyState icon="directions_car" title="Araçlar yüklenemedi" message={error}>
          <Button variant="tonal" label="Tekrar dene" onPress={reload} />
        </EmptyState>
      )}

      <Button variant="tonal" icon="add" label="Araç ekle" onPress={openAddVehicle} />

      <ActionSheet
        visible={menuFor !== null}
        title={menuFor?.name ?? ''}
        message={menuFor ? `${menuFor.batteryKwh} kWh batarya · ${menuFor.connectors}` : undefined}
        actions={[
          ...(menuFor && menuFor.id !== defaultVehicleId
            ? [
                {
                  label: 'Varsayılan araç yap',
                  icon: 'star' as const,
                  onPress: () =>
                    setDefaultVehicle(menuFor.id).then(
                      () => showToast(`${menuFor.name} varsayılan araç yapıldı`),
                      fail,
                    ),
                },
              ]
            : []),
          {
            label: 'Aracı sil',
            icon: 'delete',
            destructive: true,
            onPress: () => setDeleting(menuFor),
          },
        ]}
        onClose={() => setMenuFor(null)}
      />
      <ActionSheet
        visible={deleting !== null}
        title="Araç silinsin mi?"
        message={`${deleting?.name ?? ''} garajınızdan kaldırılacak.`}
        actions={[
          {
            label: 'Evet, sil',
            icon: 'delete',
            destructive: true,
            onPress: () => {
              if (!deleting) return;
              removeVehicle(deleting.id).then(
                () => showToast(`${deleting.name} silindi`, { tone: 'warning' }),
                fail,
              );
            },
          },
        ]}
        onClose={() => setDeleting(null)}
      />
    </TabScreen>
  );
}

const styles = StyleSheet.create({
  card: {
    flexDirection: 'row',
    alignItems: 'flex-start',
    gap: 14,
    paddingRight: 6,
  },
  details: {
    flex: 1,
    gap: 2,
  },
  nameRow: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 8,
  },
  shrink: {
    flexShrink: 1,
  },
});
