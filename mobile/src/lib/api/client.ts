import { API_BASE_URL } from '@/lib/api/config';
import { clearRefreshToken, loadRefreshToken, saveRefreshToken } from '@/lib/api/token-store';
import type { AuthResponse } from '@/lib/api/types';

const TIMEOUT_MS = 20_000;

/**
 * A failed request. `message` is Turkish and can be shown as is: the API writes it, or it
 * explains that the server could not be reached.
 */
export class ApiError extends Error {
  constructor(
    readonly status: number,
    readonly code: string,
    message: string,
    /** Field name (camelCase) → messages, for validation errors. */
    readonly fieldErrors: Record<string, string[]> = {},
  ) {
    super(message);
    this.name = 'ApiError';
  }
}

/** The message to show for any error a request may throw. */
export function errorMessage(error: unknown) {
  if (error instanceof ApiError) {
    // Validation errors carry a generic title; the first field message says what is wrong.
    const first = Object.values(error.fieldErrors)[0]?.[0];
    return error.code === 'validation_failed' && first ? first : error.message;
  }
  return 'Beklenmeyen bir hata oluştu. Lütfen tekrar deneyin.';
}

// ---- Session -------------------------------------------------------------------------------

let accessToken: string | null = null;
let refreshToken: string | null = null;
let refreshing: Promise<boolean> | null = null;
let onSessionEnded: (() => void) | null = null;

/** Called when the refresh token stops working, so the app can return to the login screen. */
export function setSessionEndedHandler(handler: (() => void) | null) {
  onSessionEnded = handler;
}

export async function startSession(auth: AuthResponse) {
  accessToken = auth.accessToken;
  refreshToken = auth.refreshToken;
  await saveRefreshToken(auth.refreshToken);
}

export async function endSession() {
  accessToken = null;
  refreshToken = null;
  await clearRefreshToken();
}

export function currentRefreshToken() {
  return refreshToken;
}

/** Restores the session saved on the device. Returns the profile, or null when signed out. */
export async function restoreSession(): Promise<AuthResponse | null> {
  refreshToken = await loadRefreshToken();
  if (!refreshToken) return null;
  try {
    const auth = await post<AuthResponse>('/api/auth/refresh', { refreshToken }, { auth: false });
    await startSession(auth);
    return auth;
  } catch (error) {
    // Only a rejected token signs the user out; without a network the token is kept for later.
    if (error instanceof ApiError && error.status === 401) await endSession();
    throw error;
  }
}

/** One refresh at a time: requests that fail together wait for the same new token. */
function refreshAccessToken() {
  refreshing ??= (async () => {
    const token = refreshToken;
    if (!token) return false;
    try {
      const auth = await send<AuthResponse>('POST', '/api/auth/refresh', { refreshToken: token }, false);
      await startSession(auth);
      return true;
    } catch (error) {
      if (error instanceof ApiError && error.status === 401) {
        await endSession();
        onSessionEnded?.();
      }
      return false;
    } finally {
      refreshing = null;
    }
  })();
  return refreshing;
}

// ---- Requests ------------------------------------------------------------------------------

type Options = { auth?: boolean };

async function send<T>(method: string, path: string, body: unknown, auth: boolean): Promise<T> {
  const headers: Record<string, string> = { Accept: 'application/json' };
  if (body !== undefined) headers['Content-Type'] = 'application/json';
  if (auth && accessToken) headers.Authorization = `Bearer ${accessToken}`;

  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), TIMEOUT_MS);
  let response: Response;
  try {
    response = await fetch(`${API_BASE_URL}${path}`, {
      method,
      headers,
      body: body === undefined ? undefined : JSON.stringify(body),
      signal: controller.signal,
    });
  } catch {
    throw new ApiError(
      0,
      'network',
      'Sunucuya ulaşılamadı. İnternet bağlantınızı kontrol edip tekrar deneyin.',
    );
  } finally {
    clearTimeout(timer);
  }

  if (response.status === 204) return undefined as T;

  const text = await response.text();
  const data = text ? safeJson(text) : undefined;

  if (!response.ok) {
    const problem = (data ?? {}) as {
      title?: string;
      code?: string;
      errors?: Record<string, string[]>;
    };
    throw new ApiError(
      response.status,
      problem.code ?? `http_${response.status}`,
      problem.title ?? 'İşlem tamamlanamadı. Lütfen tekrar deneyin.',
      camelKeys(problem.errors ?? {}),
    );
  }
  return data as T;
}

async function request<T>(method: string, path: string, body?: unknown, options: Options = {}) {
  const auth = options.auth ?? true;
  try {
    return await send<T>(method, path, body, auth);
  } catch (error) {
    // An expired access token (not, say, a wrong password): refresh once and try again.
    const expired =
      error instanceof ApiError &&
      error.status === 401 &&
      (error.code === 'unauthenticated' || error.code === 'http_401');
    if (auth && expired) {
      if (await refreshAccessToken()) return send<T>(method, path, body, auth);
    }
    throw error;
  }
}

export const get = <T>(path: string, options?: Options) => request<T>('GET', path, undefined, options);
export const post = <T>(path: string, body?: unknown, options?: Options) =>
  request<T>('POST', path, body ?? {}, options);
export const put = <T>(path: string, body?: unknown, options?: Options) =>
  request<T>('PUT', path, body ?? {}, options);
export const patch = <T>(path: string, body?: unknown, options?: Options) =>
  request<T>('PATCH', path, body ?? {}, options);
export const del = <T = void>(path: string, body?: unknown, options?: Options) =>
  request<T>('DELETE', path, body, options);

/** Query string from the defined values; arrays repeat the key. */
export function query(params: Record<string, string | number | boolean | undefined | null | (string | number)[]>) {
  const parts: string[] = [];
  for (const [key, value] of Object.entries(params)) {
    if (value === undefined || value === null) continue;
    for (const item of Array.isArray(value) ? value : [value]) {
      parts.push(`${encodeURIComponent(key)}=${encodeURIComponent(String(item))}`);
    }
  }
  return parts.length ? `?${parts.join('&')}` : '';
}

function safeJson(text: string): unknown {
  try {
    return JSON.parse(text);
  } catch {
    return undefined;
  }
}

/** ASP.NET may name fields "Email" or "$.email"; normalise to "email". */
function camelKeys(errors: Record<string, string[]>) {
  const result: Record<string, string[]> = {};
  for (const [key, value] of Object.entries(errors)) {
    const name = key.replace(/^\$\./, '');
    result[name.charAt(0).toLowerCase() + name.slice(1)] = value;
  }
  return result;
}
