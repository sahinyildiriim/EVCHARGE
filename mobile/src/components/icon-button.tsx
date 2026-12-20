import { Pressable, StyleSheet } from 'react-native';

import { Icon, type IconName } from '@/components/icon';
import { tapHaptic } from '@/constants/haptics';
import { Brand, BrandFill, MinTouch, Radius } from '@/constants/theme';
import { useTheme } from '@/hooks/use-theme';

type IconButtonProps = {
  icon: IconName;
  /** Read by screen readers; the button has no visible text. */
  label: string;
  onPress: () => void;
  /**
   * `filled` is the brand fill for a screen's main action (e.g. add), `tonal` a neutral
   * grey for secondary ones (e.g. map), `plain` no background (e.g. back, settings).
   */
  variant?: 'filled' | 'tonal' | 'plain';
  /** Overrides the icon colour of `tonal` and `plain`. */
  color?: string;
  selected?: boolean;
};

/** Icon-only button, at least 44 × 44 so it is easy to hit. */
export function IconButton({
  icon,
  label,
  onPress,
  variant = 'tonal',
  color,
  selected,
}: IconButtonProps) {
  const theme = useTheme();
  const iconColor = variant === 'filled' ? Brand.onBrand : (color ?? theme.onSurface);

  return (
    <Pressable
      role="button"
      aria-label={label}
      aria-pressed={selected}
      hitSlop={4}
      onPress={() => {
        tapHaptic();
        onPress();
      }}
      style={({ pressed }) => [
        styles.button,
        variant === 'filled' && BrandFill,
        variant === 'tonal' && { backgroundColor: theme.fill },
        variant === 'plain' && styles.plain,
        pressed && styles.pressed,
      ]}>
      <Icon name={icon} size={variant === 'plain' ? 24 : 22} color={iconColor} />
    </Pressable>
  );
}

const styles = StyleSheet.create({
  button: {
    width: MinTouch - 4,
    height: MinTouch - 4,
    margin: 2,
    alignItems: 'center',
    justifyContent: 'center',
    borderRadius: Radius.md,
  },
  plain: {
    borderRadius: MinTouch / 2,
  },
  pressed: {
    opacity: 0.6,
  },
});
