import { StyleSheet, View, type ViewProps } from 'react-native';

import { Icon, type IconName } from '@/components/icon';
import { Radius, type ThemeColor } from '@/constants/theme';
import { useTheme } from '@/hooks/use-theme';

type IconTileProps = ViewProps & {
  icon: IconName;
  size: number;
  iconSize: number;
  themeColor?: ThemeColor;
};

/** Icon on a neutral rounded square, e.g. at the start of a vehicle or station card. */
export function IconTile({
  icon,
  size,
  iconSize,
  themeColor = 'onSurface',
  style,
  ...rest
}: IconTileProps) {
  const theme = useTheme();

  return (
    <View
      style={[styles.tile, { width: size, height: size, backgroundColor: theme.fill }, style]}
      {...rest}>
      <Icon name={icon} size={iconSize} color={theme[themeColor]} />
    </View>
  );
}

const styles = StyleSheet.create({
  tile: {
    alignItems: 'center',
    justifyContent: 'center',
    borderRadius: Radius.md,
  },
});
