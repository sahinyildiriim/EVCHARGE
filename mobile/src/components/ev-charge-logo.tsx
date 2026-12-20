import { Image } from 'expo-image';
import { StyleSheet, View } from 'react-native';

import { Colors } from '@/constants/theme';
import { useTheme } from '@/hooks/use-theme';

export function EVChargeLogo() {
  const theme = useTheme();

  return (
    // The logo artwork has a white background, so it sits on a white disc in both modes.
    <View style={[styles.badge, { borderColor: theme.outlineVariant }]}>
      <Image
        source={require('@/assets/images/evcharge-logo.png')}
        style={styles.image}
        accessibilityLabel="EVCharge logosu"
      />
    </View>
  );
}

const styles = StyleSheet.create({
  badge: {
    width: 112,
    height: 112,
    alignItems: 'center',
    justifyContent: 'center',
    borderRadius: 56,
    borderWidth: StyleSheet.hairlineWidth,
    backgroundColor: Colors.light.surfaceLowest,
    overflow: 'hidden',
  },
  image: {
    width: 104,
    height: 104,
  },
});
