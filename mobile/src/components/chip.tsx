import { StyleSheet, View } from 'react-native';

import { Icon, type IconName } from '@/components/icon';
import { ThemedText, type ThemedTextProps } from '@/components/themed-text';
import { Radius } from '@/constants/theme';
import { useTheme } from '@/hooks/use-theme';

type ChipProps = {
  label: string;
  icon?: IconName;
  /** `neutral` is a grey tag for facts; `accent` a soft purple one for a highlighted state. */
  tone?: 'accent' | 'neutral';
  type?: ThemedTextProps['type'];
};

/** Small, non-interactive tag, e.g. "Varsayılan" or "AC 11 kW". */
export function Chip({ label, icon, tone = 'neutral', type = 'labelMd' }: ChipProps) {
  const theme = useTheme();
  const accent = tone === 'accent';

  return (
    <View style={[styles.chip, { backgroundColor: accent ? theme.accentTint : theme.fill }]}>
      {icon && (
        <Icon name={icon} size={14} color={accent ? theme.accent : theme.onSurfaceVariant} />
      )}
      <ThemedText type={type} themeColor={accent ? 'accent' : 'onSurface'}>
        {label}
      </ThemedText>
    </View>
  );
}

const styles = StyleSheet.create({
  chip: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 4,
    paddingHorizontal: 8,
    paddingVertical: 3,
    borderRadius: Radius.sm - 2,
  },
});
