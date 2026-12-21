import { Lato_400Regular } from '@expo-google-fonts/lato/400Regular';
import { Lato_700Bold } from '@expo-google-fonts/lato/700Bold';
import { Poppins_700Bold } from '@expo-google-fonts/poppins/700Bold';
import { useFonts } from 'expo-font';
import { DarkTheme, DefaultTheme, Stack, ThemeProvider } from 'expo-router';
import * as SplashScreen from 'expo-splash-screen';

import { AnimatedSplashOverlay } from '@/components/animated-icon';
import { Colors } from '@/constants/theme';
import { AccountProvider } from '@/hooks/use-account';
import { AppearanceProvider } from '@/hooks/use-appearance';
import { AppointmentsProvider } from '@/hooks/use-appointments';
import { AuthProvider, useAuth } from '@/hooks/use-auth';
import { ChargingProvider } from '@/hooks/use-charging';
import { useColorScheme } from '@/hooks/use-color-scheme';
import { LocationProvider } from '@/hooks/use-location';
import { StationFiltersProvider } from '@/hooks/use-station-filters';
import { StationsProvider } from '@/hooks/use-stations';
import { ToastProvider } from '@/hooks/use-toast';
import { VehiclesProvider } from '@/hooks/use-vehicles';

SplashScreen.preventAutoHideAsync();

/** React Navigation's theme in the app's palette, so screen transitions show the same greys. */
function navigationTheme(scheme: 'light' | 'dark') {
  const base = scheme === 'dark' ? DarkTheme : DefaultTheme;
  const colors = Colors[scheme];
  return {
    ...base,
    colors: {
      ...base.colors,
      primary: colors.primary,
      background: colors.surface,
      card: colors.surfaceLowest,
      text: colors.onSurface,
      border: colors.outlineVariant,
      notification: colors.danger,
    },
  };
}

export default function RootLayout() {
  // Outermost, so everything below (including the navigation theme) sees the choice.
  return (
    <AppearanceProvider>
      <App />
    </AppearanceProvider>
  );
}

function App() {
  const colorScheme = useColorScheme();
  const [fontsLoaded, fontError] = useFonts({
    Lato_400Regular,
    Lato_700Bold,
    Poppins_700Bold,
  });

  // The splash screen stays up until AnimatedSplashOverlay mounts and hides it.
  if (!fontsLoaded && !fontError) return null;

  return (
    <ThemeProvider value={navigationTheme(colorScheme)}>
      <AnimatedSplashOverlay />
      <AuthProvider>
        <AccountProvider>
          <LocationProvider>
            <StationsProvider>
              <VehiclesProvider>
                <AppointmentsProvider>
                  <ChargingProvider>
                    <StationFiltersProvider>
                      <ToastProvider>
                        <Routes />
                      </ToastProvider>
                    </StationFiltersProvider>
                  </ChargingProvider>
                </AppointmentsProvider>
              </VehiclesProvider>
            </StationsProvider>
          </LocationProvider>
        </AccountProvider>
      </AuthProvider>
    </ThemeProvider>
  );
}

/**
 * Screens for signed-out visitors and screens for drivers, each behind a guard: signing in or
 * out swaps the stack, and a deep link into the wrong half lands on the right start screen.
 */
function Routes() {
  const colorScheme = useColorScheme();
  const { status } = useAuth();

  // The splash overlay covers the screen while the saved session is checked.
  if (status === 'loading') return null;
  const signedIn = status === 'signedIn';

  return (
    <Stack
      screenOptions={{
        headerShown: false,
        animation: 'slide_from_right',
        contentStyle: { backgroundColor: Colors[colorScheme].surface },
      }}>
      <Stack.Protected guard={!signedIn} redirectTo="/stations">
        <Stack.Screen name="index" options={{ animation: 'fade' }} />
        <Stack.Screen name="register" options={{ animation: 'fade' }} />
        <Stack.Screen name="forgot-password" />
      </Stack.Protected>
      <Stack.Protected guard={signedIn} redirectTo="/">
        <Stack.Screen name="(tabs)" options={{ animation: 'fade' }} />
        {/* Filters are a temporary layer over the list, so they rise from below. */}
        <Stack.Screen
          name="filter"
          options={{ presentation: 'fullScreenModal', animation: 'slide_from_bottom' }}
        />
        <Stack.Screen name="station/[id]" />
        <Stack.Screen name="book/[id]" />
        <Stack.Screen name="charging/[id]" />
        <Stack.Screen name="charging-history" />
        <Stack.Screen name="add-vehicle" />
        <Stack.Screen name="edit-profile" />
        <Stack.Screen name="change-password" />
        <Stack.Screen name="settings" />
        <Stack.Screen name="payment-methods" />
        <Stack.Screen name="billing" />
        <Stack.Screen name="rfid-cards" />
        <Stack.Screen name="campaigns" />
        <Stack.Screen name="statistics" />
        <Stack.Screen name="support-request" />
      </Stack.Protected>
      {/* Help pages are open to everyone, e.g. the terms from the sign-up screen. */}
      <Stack.Screen name="agreements" />
      <Stack.Screen name="support" />
      <Stack.Screen name="faq" />
      <Stack.Screen name="contact" />
      <Stack.Screen name="how-to-charge" />
      <Stack.Screen name="communities" />
    </Stack>
  );
}
