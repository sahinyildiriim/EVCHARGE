import { router } from 'expo-router';
import { Pressable, StyleSheet } from 'react-native';

import { Icon } from '@/components/icon';
import { ThemedText } from '@/components/themed-text';
import { countActiveFilters, useStationFilters } from '@/hooks/use-station-filters';
import { useTheme } from '@/hooks/use-theme';

/** Opens the filter screen; filled and counting when filters are on. */
export function FilterButton() {
  const theme = useTheme();
  const { filters } = useStationFilters();
  const active = countActiveFilters(filters);

  return (
    <Pressable
      role="button"
      onPress={() => router.push('/filter')}
      aria-label={active > 0 ? `Filtrele, ${active} filtre etkin` : 'Filtrele'}
      style={({ pressed }) => [
        styles.button,
        active > 0
          ? { backgroundColor: theme.primaryTint, borderColor: theme.primary }
          : { backgroundColor: theme.surfaceLowest, borderColor: theme.outlineVariant },
        pressed && styles.pressed,
      ]}>
      <Icon name="tune" size={16} color={active > 0 ? theme.primary : theme.onSurface} />
      <ThemedText type="labelMd" themeColor={active > 0 ? 'primary' : 'onSurface'}>
        {active > 0 ? `Filtrele · ${active}` : 'Filtrele'}
      </ThemedText>
    </Pressable>
  );
}

const styles = StyleSheet.create({
  button: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 6,
    minHeight: 36,
    paddingHorizontal: 14,
    borderWidth: 1,
    borderRadius: 18,
  },
  pressed: {
    opacity: 0.7,
  },
});
