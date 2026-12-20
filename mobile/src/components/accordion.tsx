import { useState } from 'react';
import { Pressable, StyleSheet, View } from 'react-native';

import { Icon, type IconName } from '@/components/icon';
import { IconTile } from '@/components/icon-tile';
import { ThemedText } from '@/components/themed-text';
import { useTheme } from '@/hooks/use-theme';

type AccordionItemProps = {
  title: string;
  body: string;
  icon?: IconName;
};

/** Row that shows its body text when tapped, for FAQs and long documents. */
export function AccordionItem({ title, body, icon }: AccordionItemProps) {
  const theme = useTheme();
  const [open, setOpen] = useState(false);

  return (
    <View>
      <Pressable
        role="button"
        aria-expanded={open}
        onPress={() => setOpen(!open)}
        style={({ pressed }) => [styles.header, pressed && styles.pressed]}>
        {icon && <IconTile icon={icon} size={40} iconSize={20} />}
        <ThemedText type="titleMd" themeColor="onSurface" style={styles.title}>
          {title}
        </ThemedText>
        <View style={open && styles.flipped}>
          <Icon name="expand_more" size={22} color={theme.onSurfaceVariant} />
        </View>
      </Pressable>
      {open && (
        <ThemedText type="bodyMd" themeColor="onSurfaceVariant" style={styles.body}>
          {body}
        </ThemedText>
      )}
    </View>
  );
}

const styles = StyleSheet.create({
  header: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 12,
    paddingVertical: 12,
  },
  pressed: {
    opacity: 0.7,
  },
  title: {
    flex: 1,
  },
  flipped: {
    transform: [{ rotate: '180deg' }],
  },
  body: {
    paddingBottom: 12,
  },
});
