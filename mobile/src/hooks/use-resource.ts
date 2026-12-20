import { useEffect, useState } from 'react';

import { errorMessage } from '@/lib/api/client';

type State<T> = { key: string | null; data?: T; error?: string };

/**
 * Data fetched for a key, e.g. the signed-in user's id or a station and day. Loads again when
 * the key changes, and holds nothing while the key is null. Data of a previous key is never
 * shown, so switching users or days cannot flash stale rows.
 */
export function useResource<T>(key: string | null, fetcher: () => Promise<T>) {
  const [state, setState] = useState<State<T>>({ key: null });
  const [reloading, setReloading] = useState(false);

  useEffect(() => {
    if (key === null) return;
    let active = true;
    fetcher().then(
      (data) => active && setState({ key, data }),
      (error) => active && setState({ key, error: errorMessage(error) }),
    );
    return () => {
      active = false;
    };
    // The key says when to fetch; the fetcher is a new closure on every render.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [key]);

  const current = state.key === key ? state : null;

  return {
    data: current?.data,
    error: current?.error ?? null,
    loading: key !== null && (current === null || reloading),
    /** Fetches again, keeping the shown data until the new data arrives. */
    reload: async () => {
      if (key === null) return;
      setReloading(true);
      try {
        setState({ key, data: await fetcher() });
      } catch (error) {
        setState((s) => ({ ...s, key, error: errorMessage(error) }));
      } finally {
        setReloading(false);
      }
    },
    /** Changes the loaded data in place, e.g. after a save the server confirmed. */
    mutate: (update: (data: T) => T) =>
      setState((s) => (s.key === key && s.data !== undefined ? { ...s, data: update(s.data) } : s)),
  };
}
