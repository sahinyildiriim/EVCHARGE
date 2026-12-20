import * as Haptics from 'expo-haptics';
import { Platform } from 'react-native';

// Haptics are a phone feature; on the web these do nothing.
const enabled = Platform.OS !== 'web';

/** Light tap, for selections and toggles. */
export function tapHaptic() {
  if (enabled) Haptics.selectionAsync().catch(() => {});
}

/** Confirms that an action worked, e.g. a booking was made. */
export function successHaptic() {
  if (enabled) Haptics.notificationAsync(Haptics.NotificationFeedbackType.Success).catch(() => {});
}

/** Marks a destructive or blocked action. */
export function warningHaptic() {
  if (enabled) Haptics.notificationAsync(Haptics.NotificationFeedbackType.Warning).catch(() => {});
}
