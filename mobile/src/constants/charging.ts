import type { Href } from 'expo-router';

/** "4,25" */
export const formatKwh = (kwh: number) =>
  kwh.toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });

/** "05:07" under an hour, "1 sa 05 dk" above. */
export function formatElapsed(ms: number) {
  const totalSeconds = Math.floor(ms / 1000);
  const hours = Math.floor(totalSeconds / 3600);
  const minutes = Math.floor((totalSeconds % 3600) / 60);
  const seconds = totalSeconds % 60;
  const pad = (n: number) => String(n).padStart(2, '0');
  return hours > 0 ? `${hours} sa ${pad(minutes)} dk` : `${pad(minutes)}:${pad(seconds)}`;
}

/** The live screen of a running session, or the summary of a finished one. */
export const chargingHref = (id: number): Href => ({
  pathname: '/charging/[id]',
  params: { id: String(id) },
});
