import { Linking } from 'react-native';

import type { Station } from '@/constants/stations';

/** Opens the phone's maps app (or Google Maps on the web) with a route to the station. */
export function openDirections(station: Station) {
  const { latitude, longitude } = station.coordinate;
  Linking.openURL(`https://www.google.com/maps/dir/?api=1&destination=${latitude},${longitude}`);
}
