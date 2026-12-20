import { useColorScheme as useDeviceColorScheme } from 'react-native';

import { resolveScheme, useAppearancePreference } from '@/hooks/use-appearance';

/** The scheme the app is drawn in: the user's choice, or the device's when set to follow it. */
export function useColorScheme() {
  return resolveScheme(useAppearancePreference(), useDeviceColorScheme());
}
