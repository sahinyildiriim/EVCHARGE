import { createContext, use, useEffect, useState, type ReactNode } from 'react';
import { Appearance, Platform } from 'react-native';

/** `system` follows the phone's setting; the other two force a mode. */
export type AppearancePreference = 'light' | 'dark' | 'system';

type AppearanceContextValue = {
  preference: AppearancePreference;
  setPreference: (preference: AppearancePreference) => void;
};

const AppearanceContext = createContext<AppearanceContextValue | null>(null);

/** The app opens in light mode; dark mode is an opt-in under Ayarlar › Görünüm. */
const DEFAULT_PREFERENCE: AppearancePreference = 'light';

// TODO: persist the choice once the app stores settings on the device or the backend.
export function AppearanceProvider({ children }: { children: ReactNode }) {
  const [preference, setPreference] = useState<AppearancePreference>(DEFAULT_PREFERENCE);

  // Also tells the OS, so the keyboard, switches and system dialogs match the app.
  // react-native-web has no such override; there the app's own colours are enough.
  useEffect(() => {
    if (Platform.OS !== 'web') {
      Appearance.setColorScheme(preference === 'system' ? 'auto' : preference);
    }
  }, [preference]);

  return <AppearanceContext value={{ preference, setPreference }}>{children}</AppearanceContext>;
}

export function useAppearance() {
  const context = use(AppearanceContext);
  if (!context) throw new Error('useAppearance must be used inside AppearanceProvider');
  return context;
}

/** Applies the user's preference to the scheme the device reports. */
export function resolveScheme(
  preference: AppearancePreference | undefined,
  deviceScheme: string | null | undefined,
): 'light' | 'dark' {
  const choice = preference ?? DEFAULT_PREFERENCE;
  if (choice !== 'system') return choice;
  return deviceScheme === 'dark' ? 'dark' : 'light';
}

/** Like useAppearance, but also usable outside the provider (falls back to the default). */
export function useAppearancePreference() {
  return use(AppearanceContext)?.preference;
}
