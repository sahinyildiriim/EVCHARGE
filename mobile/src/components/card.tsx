import { Pressable, StyleSheet, View, type ViewProps } from 'react-native';

import { Radius } from '@/constants/theme';
import { useTheme } from '@/hooks/use-theme';

type CardProps = ViewProps & {
  /** Makes the whole card a button. */
  onPress?: () => void;
  /** Read by screen readers when the card is a button. */
  'aria-label'?: string;
};

/** White panel with a hairline border; groups related content on the grey screen. */
export function Card({ style, onPress, ...rest }: CardProps) {
  const theme = useTheme();
  const surface = [
    styles.card,
    { backgroundColor: theme.surfaceLowest, borderColor: theme.outlineVariant },
  ];

  if (!onPress) return <View style={[surface, style]} {...rest} />;

  return (
    <Pressable
      role="button"
      onPress={onPress}
      style={({ pressed }) => [surface, style, pressed && { backgroundColor: theme.surfaceLow }]}
      {...rest}
    />
  );
}

const styles = StyleSheet.create({
  card: {
    padding: 16,
    borderWidth: StyleSheet.hairlineWidth,
    borderRadius: Radius.xl,
  },
});
