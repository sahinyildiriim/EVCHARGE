import Constants from 'expo-constants';
import { Platform } from 'react-native';

/** Port of the API's http profile (backend/src/EVCharge.Api/Properties/launchSettings.json). */
const API_PORT = 5183;

/**
 * Where the API runs. `EXPO_PUBLIC_API_URL` wins when set (e.g. in mobile/.env.local).
 * Otherwise, in development, the API is assumed to run on the same computer as the Expo dev
 * server, so the phone reaches it through the address it already loads the app from.
 */
function resolveBaseUrl() {
  const override = process.env.EXPO_PUBLIC_API_URL;
  if (override) return override.replace(/\/+$/, '');

  if (Platform.OS === 'web' && typeof window !== 'undefined') {
    return `http://${window.location.hostname}:${API_PORT}`;
  }

  // e.g. "192.168.1.20:8081" when the app is opened in Expo Go.
  const host = Constants.expoConfig?.hostUri?.split(':')[0];
  return `http://${host || 'localhost'}:${API_PORT}`;
}

export const API_BASE_URL = resolveBaseUrl();
