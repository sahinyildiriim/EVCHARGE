import { router } from 'expo-router';
import { Pressable, StyleSheet, View, type StyleProp, type ViewStyle } from 'react-native';

import { Icon } from '@/components/icon';
import { ThemedText } from '@/components/themed-text';
import { chargingHref, formatKwh } from '@/constants/charging';
import { formatMoney } from '@/constants/stations';
import { Radius } from '@/constants/theme';
import { useCharging, useLiveSession } from '@/hooks/use-charging';
import { useTheme } from '@/hooks/use-theme';

/**
 * "Şarj ediliyor · 4,25 kWh · 63,30 ₺" strip shown on every screen while a car charges; a tap
 * opens the live charging screen. Renders nothing when no session is running.
 */
export function ChargingBanner({ style }: { style?: StyleProp<ViewStyle> }) {
  const { active } = useCharging();
  if (!active) return null;
  return <Banner style={style} />;
}

function Banner({ style }: { style?: StyleProp<ViewStyle> }) {
  const theme = useTheme();
  const { active } = useCharging();
  const live = useLiveSession(active);
  if (!active) return null;

  return (
    <Pressable
      role="button"
      aria-label={`Şarj ediliyor, ${formatKwh(live.energyKwh)} kilovatsaat, ${formatMoney(live.amount)} lira. Şarj ekranını aç.`}
      onPress={() => router.push(chargingHref(active.id))}
      style={({ pressed }) => [
        styles.banner,
        { backgroundColor: theme.primary },
        pressed && styles.pressed,
        style,
      ]}>
      <Icon name="bolt" size={18} color={theme.surfaceLowest} />
      <View style={styles.grow}>
        <ThemedText type="labelLg" themeColor="surfaceLowest" numberOfLines={1}>
          Şarj ediliyor · {formatKwh(live.energyKwh)} kWh · {formatMoney(live.amount)} ₺
        </ThemedText>
        <ThemedText type="bodySm" themeColor="surfaceLowest" numberOfLines={1}>
          {active.stationName}
        </ThemedText>
      </View>
      <Icon name="chevron_right" size={20} color={theme.surfaceLowest} />
    </Pressable>
  );
}

const styles = StyleSheet.create({
  banner: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 10,
    paddingHorizontal: 14,
    paddingVertical: 10,
    borderRadius: Radius.lg,
  },
  grow: {
    flex: 1,
  },
  pressed: {
    opacity: 0.85,
  },
});
