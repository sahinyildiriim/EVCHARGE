import type { ReactNode } from 'react';
import { Pressable, StyleSheet, Switch, View } from 'react-native';

import { Icon, type IconName } from '@/components/icon';
import { ThemedText } from '@/components/themed-text';
import { Brand } from '@/constants/theme';
import { useTheme } from '@/hooks/use-theme';

type ListRowProps = {
  icon: IconName;
  title: string;
  subtitle?: string;
  onPress?: () => void;
  /** Replaces the chevron at the end of the row. */
  trailing?: ReactNode;
  danger?: boolean;
};

/**
 * Settings-style row: a plain icon, a title and an optional subtitle; shows a chevron when
 * tappable. `danger` paints it red, e.g. for sign-out.
 */
export function ListRow({ icon, title, subtitle, onPress, trailing, danger }: ListRowProps) {
  const theme = useTheme();

  return (
    <Pressable
      role={onPress && 'button'}
      disabled={!onPress}
      onPress={onPress}
      style={({ pressed }) => [styles.row, pressed && styles.pressed]}>
      <Icon name={icon} size={22} color={danger ? theme.danger : theme.onSurfaceVariant} />
      <View style={styles.text}>
        <ThemedText type="bodyLg" themeColor={danger ? 'danger' : 'onSurface'}>
          {title}
        </ThemedText>
        {subtitle && (
          <ThemedText type="bodySm" themeColor="onSurfaceVariant">
            {subtitle}
          </ThemedText>
        )}
      </View>
      {trailing ??
        (onPress && !danger && (
          <Icon name="chevron_right" size={20} color={theme.onSurfaceVariant} />
        ))}
    </Pressable>
  );
}

type SwitchRowProps = {
  icon: IconName;
  title: string;
  subtitle?: string;
  value: boolean;
  onValueChange: (value: boolean) => void;
};

/** Switch in the brand colours on every platform. */
export function ThemedSwitch(props: {
  value: boolean;
  onValueChange: (value: boolean) => void;
  'aria-label': string;
}) {
  const theme = useTheme();
  // react-native-web colours the "on" thumb from its own prop, teal by default.
  const webOnly = { activeThumbColor: Brand.onBrand } as object;

  return (
    <Switch
      {...props}
      trackColor={{ true: theme.success, false: theme.fill }}
      // White in both modes, as on iOS and Android, so the knob stays visible on the dark card.
      thumbColor={Brand.onBrand}
      {...webOnly}
    />
  );
}

/** List row with an on/off switch; the whole row toggles it. */
export function SwitchRow({ icon, title, subtitle, value, onValueChange }: SwitchRowProps) {
  return (
    <ListRow
      icon={icon}
      title={title}
      subtitle={subtitle}
      onPress={() => onValueChange(!value)}
      trailing={<ThemedSwitch aria-label={title} value={value} onValueChange={onValueChange} />}
    />
  );
}

/** Hairline between rows of a card; `inset` starts it under the text of a ListRow. */
export function Divider({ inset = true }: { inset?: boolean }) {
  const theme = useTheme();
  return (
    <View
      style={[styles.divider, inset && styles.inset, { backgroundColor: theme.outlineVariant }]}
    />
  );
}

const styles = StyleSheet.create({
  row: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 14,
    minHeight: 52,
    paddingVertical: 10,
  },
  pressed: {
    opacity: 0.6,
  },
  text: {
    flex: 1,
    gap: 2,
  },
  divider: {
    height: StyleSheet.hairlineWidth,
  },
  // Past the row's icon, like native settings lists.
  inset: {
    marginLeft: 36,
  },
});
