import {
  TabList,
  TabSlot,
  TabTrigger,
  Tabs,
  type TabListProps,
  type TabTriggerSlotProps,
} from 'expo-router/ui';
import type { ComponentRef, Ref } from 'react';
import { Pressable, StyleSheet, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';

import { Icon, type IconName } from '@/components/icon';
import { ThemedText } from '@/components/themed-text';
import { tapHaptic } from '@/constants/haptics';
import { useTheme } from '@/hooks/use-theme';

export default function AppTabs() {
  return (
    <Tabs>
      {/* TabSlot doesn't shrink by default, so long screens grew past the window and could
          not scroll; letting it shrink bounds each screen's ScrollView. */}
      <TabSlot style={styles.slot} />
      <TabList asChild>
        <TabBar>
          <TabTrigger name="stations" href="/stations" asChild>
            <TabButton icon="ev_station" label="İstasyonlar" />
          </TabTrigger>
          <TabTrigger name="map" href="/map" asChild>
            <TabButton icon="map" label="Harita" />
          </TabTrigger>
          <TabTrigger name="appointments" href="/appointments" asChild>
            <TabButton icon="calendar_month" label="Randevular" />
          </TabTrigger>
          <TabTrigger name="vehicles" href="/vehicles" asChild>
            <TabButton icon="directions_car" label="Araçlar" />
          </TabTrigger>
          <TabTrigger name="profile" href="/profile" asChild>
            <TabButton icon="person" label="Hesap" />
          </TabTrigger>
        </TabBar>
      </TabList>
    </Tabs>
  );
}

/** Standard docked tab bar: sits under the screen, not over it. */
function TabBar({ children, ...props }: TabListProps) {
  const theme = useTheme();
  const insets = useSafeAreaInsets();

  return (
    <View
      {...props}
      style={[
        styles.bar,
        {
          paddingBottom: Math.max(insets.bottom, 6),
          backgroundColor: theme.surfaceLowest,
          borderColor: theme.outlineVariant,
        },
      ]}>
      <View style={styles.items}>{children}</View>
    </View>
  );
}

type TabButtonProps = Omit<TabTriggerSlotProps, 'ref'> & {
  ref?: Ref<ComponentRef<typeof View>>;
  icon: IconName;
  label: string;
};

function TabButton({ icon, label, isFocused, onPress, ...props }: TabButtonProps) {
  const theme = useTheme();
  const themeColor = isFocused ? 'primary' : 'onSurfaceVariant';

  return (
    <Pressable
      {...props}
      aria-label={label}
      onPress={(event) => {
        if (!isFocused) tapHaptic();
        onPress?.(event);
      }}
      style={({ pressed }) => [styles.tab, pressed && styles.pressed]}>
      <Icon name={icon} size={24} color={theme[themeColor]} />
      <ThemedText
        type={isFocused ? 'labelMd' : 'bodySm'}
        themeColor={themeColor}
        numberOfLines={1}
        style={styles.label}>
        {label}
      </ThemedText>
    </Pressable>
  );
}

const styles = StyleSheet.create({
  slot: {
    flexShrink: 1,
    minHeight: 0,
  },
  bar: {
    borderTopWidth: StyleSheet.hairlineWidth,
  },
  items: {
    flexDirection: 'row',
    width: '100%',
    // Keeps the five tabs close together on tablets and the web.
    maxWidth: 560,
    alignSelf: 'center',
  },
  tab: {
    flex: 1,
    alignItems: 'center',
    gap: 2,
    paddingTop: 8,
    paddingBottom: 4,
    minHeight: 52,
  },
  pressed: {
    opacity: 0.6,
  },
  label: {
    fontSize: 11,
    lineHeight: 14,
  },
});
