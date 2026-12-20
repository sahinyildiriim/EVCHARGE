import { Pressable, StyleSheet, type StyleProp, type ViewStyle } from 'react-native';

import { Icon, type IconName } from '@/components/icon';
import { ThemedText } from '@/components/themed-text';
import { tapHaptic } from '@/constants/haptics';
import { Brand, BrandFill, Radius } from '@/constants/theme';
import { useTheme } from '@/hooks/use-theme';

type ButtonProps = {
  label: string;
  onPress: () => void;
  icon?: IconName;
  /**
   * `primary` is the solid brand button (one per screen), `tonal` a neutral grey one for
   * secondary actions, `outline` a bordered one and `danger` a soft red one for destructive
   * actions.
   */
  variant?: 'primary' | 'tonal' | 'outline' | 'danger';
  /** `md` is the standard 50 pt button; `sm` is for inline actions inside cards. */
  size?: 'md' | 'sm';
  disabled?: boolean;
  style?: StyleProp<ViewStyle>;
};

export function Button({
  label,
  onPress,
  icon,
  variant = 'primary',
  size = 'md',
  disabled,
  style,
}: ButtonProps) {
  const theme = useTheme();
  const color =
    variant === 'primary' ? Brand.onBrand : variant === 'danger' ? theme.danger : theme.onSurface;

  return (
    <Pressable
      role="button"
      aria-disabled={disabled}
      disabled={disabled}
      onPress={() => {
        tapHaptic();
        onPress();
      }}
      style={({ pressed }) => [
        styles.button,
        size === 'sm' && styles.small,
        variant === 'primary' && BrandFill,
        variant === 'tonal' && { backgroundColor: theme.fill },
        variant === 'danger' && { backgroundColor: theme.dangerTint },
        variant === 'outline' && {
          borderWidth: 1,
          borderColor: theme.outlineVariant,
          backgroundColor: theme.surfaceLowest,
        },
        pressed && styles.pressed,
        disabled && styles.disabled,
        style,
      ]}>
      {icon && <Icon name={icon} size={size === 'sm' ? 18 : 20} color={color} />}
      <ThemedText type="labelLg" style={{ color }} numberOfLines={1}>
        {label}
      </ThemedText>
    </Pressable>
  );
}

const styles = StyleSheet.create({
  button: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'center',
    gap: 8,
    minHeight: 50,
    paddingHorizontal: 20,
    borderRadius: Radius.lg,
  },
  small: {
    minHeight: 40,
    paddingHorizontal: 14,
    borderRadius: Radius.md,
  },
  pressed: {
    opacity: 0.75,
  },
  disabled: {
    opacity: 0.4,
  },
});
