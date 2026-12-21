/**
 * Design tokens. Screens take colours from `useTheme()` (light and dark steps of the same
 * roles) and the brand fill from `Brand`; no screen should spell out a hex value.
 *
 * The colours come from the logo: the orange of "Charge" and the charging pin, and the
 * purple of "EV" and the car. Each has one job so the screens stay calm:
 * - `primary` (orange): what the user can act on or has selected — main buttons, links,
 *   the current tab, chosen options.
 * - `accent` (purple): identity moments — the avatar, the default vehicle, the charts.
 * - `danger` (red): bad news and destructive actions — busy stations, errors, delete.
 * Neutral greys carry everything else. Nothing uses gradients or glows.
 *
 * The logo's own orange (#F8683A) is too light for white text, so text and fills use a
 * deeper step of the same hue that keeps 4.5:1 contrast (WCAG AA).
 */

import '@/global.css';

export const Colors = {
  light: {
    primary: '#CF4818',
    /** Soft orange behind selected items. */
    primaryTint: '#FDEEE7',
    accent: '#4E2084',
    accentTint: '#F1EBF8',
    danger: '#C62828',
    dangerTint: '#FDECEC',
    secondary: '#52525B',
    tertiary: '#6D28D9',
    success: '#15803D',
    /** Screen background. */
    surface: '#F6F6F7',
    /** Cards, sheets, the tab bar and inputs. */
    surfaceLowest: '#FFFFFF',
    /** Pressed rows and quiet panels inside a card. */
    surfaceLow: '#F1F1F3',
    /** Neutral fill for chips, secondary buttons and icon tiles. */
    fill: '#EDEDF0',
    onSurface: '#18181B',
    onSurfaceVariant: '#65656D',
    outlineVariant: '#E2E2E6',
    /** Backdrop behind sheets and dialogs. */
    scrim: 'rgba(24, 24, 27, 0.45)',
    /** Background of the toast, the one dark surface in light mode. */
    inverseSurface: '#27272A',
    onInverseSurface: '#FAFAFA',
  },
  dark: {
    primary: '#FF9466',
    primaryTint: '#3A2218',
    accent: '#C4A5F0',
    accentTint: '#2A2140',
    danger: '#FF7A7A',
    dangerTint: '#3A1A1C',
    secondary: '#D4D4D8',
    tertiary: '#C4B5FD',
    success: '#4ADE80',
    surface: '#0E0E10',
    surfaceLowest: '#18181B',
    surfaceLow: '#222226',
    fill: '#2A2A2F',
    onSurface: '#F4F4F5',
    onSurfaceVariant: '#A1A1AA',
    outlineVariant: '#2F2F35',
    scrim: 'rgba(0, 0, 0, 0.6)',
    inverseSurface: '#F4F4F5',
    onInverseSurface: '#18181B',
  },
} as const;

export type ThemeColor = keyof typeof Colors.light & keyof typeof Colors.dark;

/** Brand colours; the same in light and dark mode. */
export const Brand = {
  /** Deep step of the logo orange, for fills that carry white text. */
  orange: '#CF4818',
  /** The logo's own orange and purple, for artwork without text on it. */
  logoOrange: '#F8683A',
  logoPurple: '#4E2084',
  /** Text and icons on the brand fill. */
  onBrand: '#FFFFFF',
  /** Near-black for drawn objects such as the saved payment cards. */
  ink: '#232327',
  /** The driver's dot on the map: the blue every maps app uses, so it reads at a glance. */
  userLocation: '#1A73E8',
} as const;

/** Solid brand fill for the one main button of a screen. */
export const BrandFill = {
  backgroundColor: Brand.orange,
} as const;

/** Corner radii: small controls, buttons and inputs, cards, sheets. */
export const Radius = {
  sm: 8,
  md: 10,
  lg: 12,
  xl: 14,
  sheet: 16,
} as const;

/** Smallest comfortable touch target, per the iOS and Material guidelines. */
export const MinTouch = 44;

export const MaxContentWidth = 720;
