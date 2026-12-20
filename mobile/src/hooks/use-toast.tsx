import { createContext, use, useEffect, useRef, useState, type ReactNode } from 'react';
import { Animated, Platform, Pressable, StyleSheet } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';

import { Icon, type IconName } from '@/components/icon';
import { ThemedText } from '@/components/themed-text';
import { successHaptic, warningHaptic } from '@/constants/haptics';
import { MaxContentWidth, Radius } from '@/constants/theme';
import { useTheme } from '@/hooks/use-theme';

type ToastOptions = {
  /** `success` also vibrates, `warning` vibrates differently; `info` is silent. */
  tone?: 'success' | 'warning' | 'info';
  icon?: IconName;
};

type Toast = ToastOptions & { id: number; message: string };

type ToastContextValue = { showToast: (message: string, options?: ToastOptions) => void };

const ToastContext = createContext<ToastContextValue | null>(null);

const VISIBLE_MS = 2600;
const useNativeDriver = Platform.OS !== 'web';

/** Short confirmation that slides in under the status bar, e.g. "Randevu oluşturuldu". */
export function ToastProvider({ children }: { children: ReactNode }) {
  const [toast, setToast] = useState<Toast | null>(null);

  const showToast: ToastContextValue['showToast'] = (message, options = {}) => {
    const tone = options.tone ?? 'success';
    if (tone === 'success') successHaptic();
    if (tone === 'warning') warningHaptic();
    setToast({ ...options, tone, message, id: Date.now() });
  };

  return (
    <ToastContext value={{ showToast }}>
      {children}
      {toast && <ToastView key={toast.id} toast={toast} onDone={() => setToast(null)} />}
    </ToastContext>
  );
}

function ToastView({ toast, onDone }: { toast: Toast; onDone: () => void }) {
  const theme = useTheme();
  const insets = useSafeAreaInsets();
  const progress = useRef(new Animated.Value(0)).current;

  useEffect(() => {
    const animation = Animated.sequence([
      Animated.spring(progress, { toValue: 1, useNativeDriver, damping: 18, stiffness: 220 }),
      Animated.delay(VISIBLE_MS),
      Animated.timing(progress, { toValue: 0, duration: 180, useNativeDriver }),
    ]);
    animation.start(({ finished }) => finished && onDone());
    return () => animation.stop();
  }, [progress, onDone]);

  const icon =
    toast.icon ??
    (toast.tone === 'warning' ? 'info' : toast.tone === 'info' ? 'info' : 'check_circle');
  const iconColor = toast.tone === 'success' ? theme.success : theme.onInverseSurface;

  return (
    <Animated.View
      pointerEvents="box-none"
      style={[
        styles.wrap,
        {
          top: insets.top + 8,
          opacity: progress,
          transform: [
            { translateY: progress.interpolate({ inputRange: [0, 1], outputRange: [-24, 0] }) },
          ],
        },
      ]}>
      <Pressable
        role="alert"
        aria-live="polite"
        onPress={onDone}
        style={[styles.toast, { backgroundColor: theme.inverseSurface }]}>
        <Icon name={icon} size={20} color={iconColor} />
        <ThemedText type="labelLg" themeColor="onInverseSurface" style={styles.text}>
          {toast.message}
        </ThemedText>
      </Pressable>
    </Animated.View>
  );
}

export function useToast() {
  const context = use(ToastContext);
  if (!context) throw new Error('useToast must be used inside ToastProvider');
  return context.showToast;
}

const styles = StyleSheet.create({
  wrap: {
    position: 'absolute',
    left: 16,
    right: 16,
    alignItems: 'center',
    zIndex: 1000,
  },
  toast: {
    width: '100%',
    maxWidth: MaxContentWidth / 1.6,
    flexDirection: 'row',
    alignItems: 'center',
    gap: 12,
    paddingHorizontal: 16,
    paddingVertical: 14,
    borderRadius: Radius.lg,
    boxShadow: '0 10px 30px rgba(0, 0, 0, 0.25)',
  },
  text: {
    flex: 1,
  },
});
