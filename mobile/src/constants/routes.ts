import type { Href } from 'expo-router';

/** Typed routes only accept dynamic paths in this object form. */
export const stationHref = (id: number): Href => ({
  pathname: '/station/[id]',
  params: { id: String(id) },
});

export const bookHref = (id: number): Href => ({
  pathname: '/book/[id]',
  params: { id: String(id) },
});

/** The map, showing the driving route to the station. */
export const directionsHref = (id: number): Href => ({
  pathname: '/map',
  params: { route: String(id) },
});
