import * as SecureStore from 'expo-secure-store';
import { Platform } from 'react-native';

/** Only the refresh token is kept on the device; access tokens live in memory. */
const KEY = 'evcharge.refreshToken';

// SecureStore has no web implementation; the web build is only used during development.
const web = Platform.OS === 'web';

export async function loadRefreshToken(): Promise<string | null> {
  if (web) return globalThis.localStorage?.getItem(KEY) ?? null;
  try {
    return await SecureStore.getItemAsync(KEY);
  } catch {
    return null;
  }
}

export async function saveRefreshToken(token: string) {
  if (web) {
    globalThis.localStorage?.setItem(KEY, token);
    return;
  }
  await SecureStore.setItemAsync(KEY, token);
}

export async function clearRefreshToken() {
  if (web) {
    globalThis.localStorage?.removeItem(KEY);
    return;
  }
  try {
    await SecureStore.deleteItemAsync(KEY);
  } catch {
    // Nothing stored, or the keychain is unavailable: either way there is no token.
  }
}
