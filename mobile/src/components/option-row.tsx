import type { ReactNode } from 'react';
import { Pressable, StyleSheet, View } from 'react-native';

import { Icon } from '@/components/icon';
import { ThemedText } from '@/components/themed-text';
import { useTheme } from '@/hooks/use-theme';

type OptionRowProps = {
  label: string;
  /** `radio` picks one option of a group, `checkbox` toggles on its own. */
  kind: 'radio' | 'checkbox';
  selected: boolean;
  onPress: () => void;
  /** Shown before the label, e.g. an icon. */
  leading?: ReactNode;
};

/** A tappable row with a label and a radio button or checkbox at its end. */
export function OptionRow({ label, kind, selected, onPress, leading }: OptionRowProps) {
  const theme = useTheme();

  return (
    <Pressable
      role={kind}
      aria-checked={selected}
      onPress={onPress}
      style={({ pressed }) => [styles.row, pressed && styles.pressed]}>
      {leading}
      <ThemedText type="bodyMd" themeColor="onSurface" style={styles.label}>
        {label}
      </ThemedText>
      {kind === 'radio' ? (
        <View
          style={[styles.radio, { borderColor: selected ? theme.primary : theme.outlineVariant }]}>
          {selected && <View style={[styles.radioDot, { backgroundColor: theme.primary }]} />}
        </View>
      ) : (
        <View
          style={[
            styles.checkbox,
            selected
              ? { backgroundColor: theme.primary, borderColor: theme.primary }
              : { borderColor: theme.outlineVariant },
          ]}>
          {selected && <Icon name="check" size={16} color={theme.surfaceLowest} />}
        </View>
      )}
    </Pressable>
  );
}

const styles = StyleSheet.create({
  row: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 12,
    minHeight: 48,
  },
  pressed: {
    opacity: 0.7,
  },
  label: {
    flex: 1,
    fontSize: 15,
  },
  radio: {
    width: 22,
    height: 22,
    alignItems: 'center',
    justifyContent: 'center',
    borderWidth: 2,
    borderRadius: 11,
  },
  radioDot: {
    width: 10,
    height: 10,
    borderRadius: 5,
  },
  checkbox: {
    width: 22,
    height: 22,
    alignItems: 'center',
    justifyContent: 'center',
    borderWidth: 2,
    borderRadius: 6,
  },
});
