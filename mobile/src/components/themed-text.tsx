import { StyleSheet, Text, type TextProps } from 'react-native';

import type { ThemeColor } from '@/constants/theme';
import { useTheme } from '@/hooks/use-theme';

export type ThemedTextProps = TextProps & {
  type?: keyof typeof styles;
  themeColor?: ThemeColor;
};

export function ThemedText({
  style,
  type = 'bodyMd',
  themeColor = 'onSurface',
  ...rest
}: ThemedTextProps) {
  const theme = useTheme();

  return <Text style={[{ color: theme[themeColor] }, styles[type], style]} {...rest} />;
}

const styles = StyleSheet.create({
  /** Sentence-case label above a group of rows, e.g. "Hesap". */
  eyebrow: {
    fontFamily: 'Lato_700Bold',
    fontSize: 13,
    lineHeight: 18,
    letterSpacing: 0.1,
  },
  /** Page title at the top of a tab. Poppins is kept for page titles only. */
  displayLg: {
    fontFamily: 'Poppins_700Bold',
    fontSize: 26,
    lineHeight: 32,
    letterSpacing: -0.4,
  },
  headlineMd: {
    fontFamily: 'Poppins_700Bold',
    fontSize: 19,
    lineHeight: 25,
    letterSpacing: -0.2,
  },
  titleLg: {
    fontFamily: 'Lato_700Bold',
    fontSize: 17,
    lineHeight: 22,
  },
  titleMd: {
    fontFamily: 'Lato_700Bold',
    fontSize: 16,
    lineHeight: 21,
  },
  /** Row titles in lists and settings. */
  bodyLg: {
    fontFamily: 'Lato_400Regular',
    fontSize: 16,
    lineHeight: 22,
  },
  bodyMd: {
    fontFamily: 'Lato_400Regular',
    fontSize: 14,
    lineHeight: 20,
  },
  bodySm: {
    fontFamily: 'Lato_400Regular',
    fontSize: 13,
    lineHeight: 18,
  },
  labelLg: {
    fontFamily: 'Lato_700Bold',
    fontSize: 15,
    lineHeight: 20,
  },
  labelMd: {
    fontFamily: 'Lato_700Bold',
    fontSize: 13,
    lineHeight: 18,
  },
  /** Numbers that line up: prices, power, codes. */
  monoMd: {
    fontFamily: 'Lato_700Bold',
    fontSize: 14,
    lineHeight: 19,
    fontVariant: ['tabular-nums'],
  },
});
