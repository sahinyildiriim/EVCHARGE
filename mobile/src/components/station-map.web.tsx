import { router } from 'expo-router';
import { Pressable, StyleSheet, View } from 'react-native';

import { IconTile } from '@/components/icon-tile';
import { ThemedText } from '@/components/themed-text';
import { useTheme } from '@/hooks/use-theme';

import type { StationMapProps } from './station-map';

/** react-native-maps has no web version, so the web build points to the list instead. */
export function StationMap({ padding }: StationMapProps) {
  const theme = useTheme();

  return (
    <View
      style={[
        styles.container,
        {
          backgroundColor: theme.surfaceLow,
          paddingTop: padding.top,
          paddingBottom: padding.bottom,
        },
      ]}>
      <View style={styles.content}>
        <IconTile icon="map" size={64} iconSize={30} />
        <ThemedText type="titleLg" themeColor="onSurface" style={styles.center}>
          Harita mobil uygulamada
        </ThemedText>
        <ThemedText type="bodyMd" themeColor="onSurfaceVariant" style={styles.center}>
          İstasyonları haritada görmek için uygulamayı telefonunuzda açın.
        </ThemedText>
        <Pressable
          role="button"
          onPress={() => router.navigate('/stations')}
          style={({ pressed }) => [pressed && styles.pressed]}>
          <ThemedText type="labelLg" themeColor="primary">
            İstasyonları liste olarak gör
          </ThemedText>
        </Pressable>
      </View>
    </View>
  );
}

const styles = StyleSheet.create({
  container: {
    ...StyleSheet.absoluteFill,
    alignItems: 'center',
    justifyContent: 'center',
  },
  content: {
    maxWidth: 320,
    alignItems: 'center',
    gap: 8,
    padding: 24,
  },
  center: {
    textAlign: 'center',
  },
  pressed: {
    opacity: 0.7,
  },
});
