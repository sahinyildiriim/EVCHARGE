import { router } from 'expo-router';
import { StyleSheet, View } from 'react-native';

import { Button } from '@/components/button';
import { Card } from '@/components/card';
import type { IconName } from '@/components/icon';
import { IconTile } from '@/components/icon-tile';
import { StackScreen } from '@/components/stack-screen';
import { ThemedText } from '@/components/themed-text';
import { useTheme } from '@/hooks/use-theme';

const STEPS: { icon: IconName; title: string; body: string }[] = [
  {
    icon: 'map',
    title: 'İstasyonu bulun',
    body: 'Harita ya da liste üzerinden aracınızın soketine uygun, müsait bir istasyon seçin.',
  },
  {
    icon: 'calendar_month',
    title: 'Randevu alın',
    body: 'İsterseniz saat seçip yerinizi ayırtın; böylece vardığınızda soket sizi bekler.',
  },
  {
    icon: 'electrical_services',
    title: 'Kabloyu takın',
    body: 'Aracı park edin, kabloyu önce araca sonra üniteye (ya da ünitenin kablosunu araca) takın.',
  },
  {
    icon: 'nfc',
    title: 'Şarjı başlatın',
    body: 'RFID kartınızı okuyucuya yaklaştırın ya da uygulamadan istasyonu seçerek şarjı başlatın.',
  },
  {
    icon: 'check_circle',
    title: 'Bitirin ve ödeyin',
    body: 'Şarjı uygulamadan ya da kartınızla durdurun. Ücret varsayılan kartınızdan otomatik çekilir.',
  },
];

export default function HowToChargeScreen() {
  const theme = useTheme();

  return (
    <StackScreen title="Nasıl Şarj Ederim?" backHref="/support">
      {STEPS.map((step, index) => (
        <View key={step.title} style={styles.step}>
          <View style={styles.rail}>
            <View style={[styles.number, { backgroundColor: theme.primary }]}>
              <ThemedText type="labelMd" themeColor="surfaceLowest">
                {index + 1}
              </ThemedText>
            </View>
            {index < STEPS.length - 1 && (
              <View style={[styles.line, { backgroundColor: theme.outlineVariant }]} />
            )}
          </View>
          <Card style={styles.card}>
            <IconTile icon={step.icon} size={40} iconSize={20} />
            <View style={styles.grow}>
              <ThemedText type="titleMd" themeColor="onSurface">
                {step.title}
              </ThemedText>
              <ThemedText type="bodySm" themeColor="onSurfaceVariant">
                {step.body}
              </ThemedText>
            </View>
          </Card>
        </View>
      ))}

      <Button label="İstasyon bul" icon="ev_station" onPress={() => router.navigate('/map')} />
    </StackScreen>
  );
}

const styles = StyleSheet.create({
  grow: {
    flex: 1,
  },
  step: {
    flexDirection: 'row',
    gap: 12,
  },
  rail: {
    alignItems: 'center',
    width: 28,
  },
  number: {
    width: 28,
    height: 28,
    alignItems: 'center',
    justifyContent: 'center',
    borderRadius: 14,
  },
  line: {
    flex: 1,
    width: 2,
    marginTop: 4,
    marginBottom: -16,
  },
  card: {
    flex: 1,
    flexDirection: 'row',
    alignItems: 'flex-start',
    gap: 12,
  },
});
