import { router, type Href } from 'expo-router';
import type { ReactNode } from 'react';
import { KeyboardAvoidingView, Platform, ScrollView, StyleSheet, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';

import { ChargingBanner } from '@/components/charging-banner';
import { IconButton } from '@/components/icon-button';
import { ThemedText } from '@/components/themed-text';
import { MaxContentWidth, MinTouch } from '@/constants/theme';
import { useTheme } from '@/hooks/use-theme';

type StackScreenProps = {
  title: string;
  /** Where the back button goes when there is no previous screen, e.g. after a deep link. */
  backHref: Href;
  /** Pinned below the scrolling content, e.g. the screen's main buttons. */
  footer?: ReactNode;
  /** Shown at the right of the top bar, e.g. an IconButton. */
  action?: ReactNode;
  /** The charging screen itself leaves out the "Şarj ediliyor" strip. */
  hideChargingBanner?: boolean;
  children: ReactNode;
};

/** Screen pushed above the tabs: a top bar with a back button, then scrolling content. */
export function StackScreen({
  title,
  backHref,
  footer,
  action,
  hideChargingBanner,
  children,
}: StackScreenProps) {
  const theme = useTheme();
  const insets = useSafeAreaInsets();
  const border = `${theme.outlineVariant}66`;

  return (
    // Lifts the content and the footer's buttons above the keyboard while typing.
    <KeyboardAvoidingView
      behavior={Platform.OS === 'ios' ? 'padding' : undefined}
      style={[styles.screen, { backgroundColor: theme.surface }]}>
      <View
        style={[
          styles.topBar,
          { paddingTop: insets.top + 4, backgroundColor: theme.surface, borderColor: border },
        ]}>
        <IconButton
          variant="plain"
          icon="arrow_back_ios_new"
          label="Geri dön"
          onPress={() => (router.canGoBack() ? router.back() : router.replace(backHref))}
        />
        <ThemedText type="titleMd" role="heading" numberOfLines={1} style={styles.title}>
          {title}
        </ThemedText>
        <View style={styles.side}>{action}</View>
      </View>

      <ScrollView
        keyboardShouldPersistTaps="handled"
        keyboardDismissMode="on-drag"
        contentContainerStyle={[
          styles.content,
          { paddingBottom: footer ? 24 : insets.bottom + 24 },
        ]}>
        {!hideChargingBanner && <ChargingBanner />}
        {children}
      </ScrollView>

      {footer && (
        <View
          style={[
            styles.footer,
            {
              paddingBottom: Math.max(insets.bottom, 16),
              backgroundColor: theme.surface,
              borderColor: border,
            },
          ]}>
          <View style={styles.footerInner}>{footer}</View>
        </View>
      )}
    </KeyboardAvoidingView>
  );
}

const styles = StyleSheet.create({
  screen: {
    flex: 1,
  },
  topBar: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    gap: 8,
    paddingHorizontal: 8,
    paddingBottom: 6,
    borderBottomWidth: StyleSheet.hairlineWidth,
  },
  title: {
    flex: 1,
    textAlign: 'center',
  },
  side: {
    width: MinTouch,
    height: MinTouch,
    alignItems: 'center',
    justifyContent: 'center',
  },
  content: {
    width: '100%',
    maxWidth: MaxContentWidth,
    alignSelf: 'center',
    paddingTop: 20,
    paddingHorizontal: 20,
    gap: 16,
  },
  footer: {
    paddingTop: 12,
    paddingHorizontal: 20,
    borderTopWidth: StyleSheet.hairlineWidth,
  },
  footerInner: {
    width: '100%',
    maxWidth: MaxContentWidth,
    alignSelf: 'center',
    flexDirection: 'row',
    gap: 12,
  },
});
