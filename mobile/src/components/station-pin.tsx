import { StyleSheet, View } from 'react-native';

import { Icon } from '@/components/icon';
import type { ThemeColor } from '@/constants/theme';
import { useTheme } from '@/hooks/use-theme';

type StationPinProps = {
  color: ThemeColor;
  /** Width of the pin; the icon scales with it. */
  size?: number;
  /** Adds a white ring, for the station picked on the map. */
  selected?: boolean;
};

/** Map-pin shaped badge: a circle with its point at the bottom. */
export function StationPin({ color, size = 34, selected }: StationPinProps) {
  const theme = useTheme();

  return (
    <View
      style={[
        styles.pin,
        {
          width: size,
          height: size,
          borderRadius: size / 2,
          borderBottomRightRadius: size / 8,
          backgroundColor: theme[color],
        },
        selected && [styles.selected, { borderColor: theme.surfaceLowest }],
      ]}>
      <View style={styles.icon}>
        <Icon name="ev_station" size={size * 0.53} color={theme.surfaceLowest} />
      </View>
    </View>
  );
}

const styles = StyleSheet.create({
  pin: {
    alignItems: 'center',
    justifyContent: 'center',
    transform: [{ rotate: '45deg' }],
  },
  selected: {
    borderWidth: 3,
    boxShadow: '0 4px 10px rgba(0, 0, 0, 0.3)',
  },
  // Undo the pin's rotation so the icon stays upright.
  icon: {
    transform: [{ rotate: '-45deg' }],
  },
});
