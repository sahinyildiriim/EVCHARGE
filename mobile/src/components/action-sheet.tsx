import { Modal, Pressable, StyleSheet, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';

import { Icon, type IconName } from '@/components/icon';
import { ThemedText } from '@/components/themed-text';
import { MaxContentWidth, Radius } from '@/constants/theme';
import { useTheme } from '@/hooks/use-theme';

export type SheetAction = {
  label: string;
  icon?: IconName;
  /** Shown in red, for deleting or leaving. */
  destructive?: boolean;
  onPress: () => void;
};

type ActionSheetProps = {
  visible: boolean;
  title: string;
  message?: string;
  actions: SheetAction[];
  onClose: () => void;
};

/**
 * Menu sliding up from the bottom, also used for confirmations. Built on Modal rather
 * than Alert because Alert's buttons do nothing on web.
 */
export function ActionSheet({ visible, title, message, actions, onClose }: ActionSheetProps) {
  const theme = useTheme();
  const insets = useSafeAreaInsets();
  const border = `${theme.outlineVariant}66`;

  return (
    <Modal visible={visible} transparent animationType="fade" onRequestClose={onClose}>
      <Pressable aria-label="Kapat" onPress={onClose} style={styles.backdrop} />
      <View
        style={[
          styles.sheet,
          { backgroundColor: theme.surfaceLowest, paddingBottom: Math.max(insets.bottom, 16) },
        ]}>
        <View style={[styles.handle, { backgroundColor: theme.outlineVariant }]} />
        <View style={styles.heading}>
          <ThemedText type="titleLg" themeColor="onSurface" role="heading">
            {title}
          </ThemedText>
          {message && (
            <ThemedText type="bodyMd" themeColor="onSurfaceVariant">
              {message}
            </ThemedText>
          )}
        </View>

        {actions.map((action) => {
          const color = action.destructive ? theme.danger : theme.onSurface;
          return (
            <Pressable
              key={action.label}
              role="button"
              onPress={() => {
                onClose();
                action.onPress();
              }}
              style={({ pressed }) => [
                styles.action,
                { borderColor: border },
                pressed && { backgroundColor: theme.surfaceLow },
              ]}>
              {action.icon && <Icon name={action.icon} size={20} color={color} />}
              <ThemedText type="labelLg" style={{ color }}>
                {action.label}
              </ThemedText>
            </Pressable>
          );
        })}

        <Pressable
          role="button"
          onPress={onClose}
          style={({ pressed }) => [
            styles.cancel,
            { backgroundColor: theme.fill },
            pressed && styles.pressed,
          ]}>
          <ThemedText type="labelLg">Vazgeç</ThemedText>
        </Pressable>
      </View>
    </Modal>
  );
}

const styles = StyleSheet.create({
  backdrop: {
    flex: 1,
    backgroundColor: 'rgba(0, 0, 0, 0.45)',
  },
  sheet: {
    width: '100%',
    maxWidth: MaxContentWidth,
    alignSelf: 'center',
    paddingHorizontal: 20,
    paddingTop: 8,
    borderTopLeftRadius: Radius.sheet,
    borderTopRightRadius: Radius.sheet,
    gap: 4,
  },
  handle: {
    alignSelf: 'center',
    width: 40,
    height: 4,
    marginBottom: 8,
    borderRadius: 2,
  },
  heading: {
    gap: 4,
    paddingBottom: 8,
  },
  action: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 12,
    minHeight: 52,
    paddingHorizontal: 4,
    borderTopWidth: 1,
  },
  cancel: {
    alignItems: 'center',
    justifyContent: 'center',
    minHeight: 52,
    marginTop: 8,
    borderRadius: Radius.lg,
  },
  pressed: {
    opacity: 0.7,
  },
});
