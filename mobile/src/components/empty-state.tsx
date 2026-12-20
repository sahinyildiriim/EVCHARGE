import type { ReactNode } from 'react';
import { StyleSheet, View } from 'react-native';

import type { IconName } from '@/components/icon';
import { IconTile } from '@/components/icon-tile';
import { ThemedText } from '@/components/themed-text';

type EmptyStateProps = {
  icon: IconName;
  title: string;
  message: string;
  /** E.g. a button that fills the empty list. */
  children?: ReactNode;
};

export function EmptyState({ icon, title, message, children }: EmptyStateProps) {
  return (
    <View style={styles.empty}>
      <IconTile
        icon={icon}
        size={56}
        iconSize={26}
        themeColor="onSurfaceVariant"
        style={styles.icon}
      />
      <ThemedText type="titleLg" style={styles.center}>
        {title}
      </ThemedText>
      <ThemedText type="bodyMd" themeColor="onSurfaceVariant" style={styles.center}>
        {message}
      </ThemedText>
      {children}
    </View>
  );
}

const styles = StyleSheet.create({
  empty: {
    alignItems: 'center',
    justifyContent: 'center',
    gap: 8,
    paddingVertical: 40,
    paddingHorizontal: 24,
  },
  icon: {
    borderRadius: 28,
    marginBottom: 4,
  },
  center: {
    textAlign: 'center',
  },
});
