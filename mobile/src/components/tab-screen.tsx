import type { ReactNode } from 'react';
import { ScrollView, StyleSheet, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';

import { ChargingBanner } from '@/components/charging-banner';
import { ThemedText } from '@/components/themed-text';
import { MaxContentWidth } from '@/constants/theme';
import { useTheme } from '@/hooks/use-theme';

type TabScreenProps = {
  /** The tab's name, e.g. "Randevular", so the title matches the tab bar. */
  title: string;
  subtitle?: string;
  /** Shown at the right of the title, e.g. an IconButton. */
  action?: ReactNode;
  children: ReactNode;
};

/** Scrollable tab page with a large left-aligned title, as in the platform's own apps. */
export function TabScreen({ title, subtitle, action, children }: TabScreenProps) {
  const theme = useTheme();
  const insets = useSafeAreaInsets();

  return (
    <ScrollView
      style={{ backgroundColor: theme.surface }}
      contentContainerStyle={[styles.content, { paddingTop: insets.top + 12 }]}>
      <View style={styles.header}>
        <View style={styles.headings}>
          <ThemedText type="displayLg" role="heading">
            {title}
          </ThemedText>
          {subtitle && <ThemedText themeColor="onSurfaceVariant">{subtitle}</ThemedText>}
        </View>
        {action && <View style={styles.actions}>{action}</View>}
      </View>
      <ChargingBanner />
      {children}
    </ScrollView>
  );
}

const styles = StyleSheet.create({
  content: {
    flexGrow: 1,
    width: '100%',
    maxWidth: MaxContentWidth,
    alignSelf: 'center',
    paddingHorizontal: 16,
    paddingBottom: 32,
    gap: 12,
  },
  header: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 8,
    marginBottom: 4,
  },
  headings: {
    flex: 1,
    gap: 2,
  },
  actions: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 4,
  },
});
