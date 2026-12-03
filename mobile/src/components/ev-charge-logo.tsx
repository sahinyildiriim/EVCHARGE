import { Image } from 'expo-image';
import { StyleSheet, View } from 'react-native';

export function EVChargeLogo() {
  return (
    <View style={styles.badge}>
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
    width: 160,
    height: 160,
    borderRadius: 80,
    borderWidth: 8,
    borderColor: '#FFEDE7',
    backgroundColor: '#FFEDE7',
    boxShadow: '0 1px 2px rgba(0, 0, 0, 0.05)',
  },
  image: {
    width: 144,
    height: 144,
    borderRadius: 72,
  },
});
