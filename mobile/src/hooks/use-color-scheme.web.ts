import { useEffect, useState } from 'react';
import { useColorScheme as useDeviceColorScheme } from 'react-native';

import { resolveScheme, useAppearancePreference } from '@/hooks/use-appearance';

/**
 * To support static rendering, the device scheme is only read on the client, after hydration.
 */
export function useColorScheme() {
  const [hasHydrated, setHasHydrated] = useState(false);

  useEffect(() => {
    setHasHydrated(true);
  }, []);

  const deviceScheme = useDeviceColorScheme();
  return resolveScheme(useAppearancePreference(), hasHydrated ? deviceScheme : 'light');
}
