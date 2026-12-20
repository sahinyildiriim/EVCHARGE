import { Pressable, StyleSheet, View } from 'react-native';

import { ThemedText } from '@/components/themed-text';
import { tapHaptic } from '@/constants/haptics';
import { Radius } from '@/constants/theme';
import { useTheme } from '@/hooks/use-theme';

type SegmentedControlProps<T extends string> = {
  options: readonly { value: T; label: string }[];
  value: T;
  onChange: (value: T) => void;
  /** `tabs` switches what the screen shows; `radio` picks a value in a form. */
  role?: 'tabs' | 'radio';
};

/** Pill switch between two to four options, e.g. Yaklaşan / Geçmiş. */
export function SegmentedControl<T extends string>({
  options,
  value,
  onChange,
  role = 'tabs',
}: SegmentedControlProps<T>) {
  const theme = useTheme();

  return (
    <View
      role={role === 'tabs' ? 'tablist' : 'radiogroup'}
      style={[styles.track, { backgroundColor: theme.fill }]}>
      {options.map((option) => {
        const selected = option.value === value;
        return (
          <Pressable
            key={option.value}
            role={role === 'tabs' ? 'tab' : 'radio'}
            aria-selected={role === 'tabs' ? selected : undefined}
            aria-checked={role === 'radio' ? selected : undefined}
            onPress={() => {
              if (selected) return;
              tapHaptic();
              onChange(option.value);
            }}
            style={[
              styles.segment,
              selected && [styles.selected, { backgroundColor: theme.surfaceLowest }],
            ]}>
            <ThemedText type="labelMd" themeColor={selected ? 'onSurface' : 'onSurfaceVariant'}>
              {option.label}
            </ThemedText>
          </Pressable>
        );
      })}
    </View>
  );
}

const styles = StyleSheet.create({
  track: {
    flexDirection: 'row',
    padding: 3,
    borderRadius: Radius.md,
  },
  segment: {
    flex: 1,
    alignItems: 'center',
    justifyContent: 'center',
    minHeight: 36,
    borderRadius: Radius.sm,
  },
  selected: {
    boxShadow: '0 1px 3px rgba(0, 0, 0, 0.08)',
  },
});
