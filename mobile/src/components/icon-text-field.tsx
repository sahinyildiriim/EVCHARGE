import { useState, type Ref } from 'react';
import {
  Pressable,
  StyleSheet,
  TextInput,
  View,
  type TextInputInstance,
  type TextInputProps,
} from 'react-native';

import { Icon, type IconName } from '@/components/icon';
import { ThemedText } from '@/components/themed-text';
import { Radius } from '@/constants/theme';
import { useTheme } from '@/hooks/use-theme';

type IconTextFieldProps = Omit<TextInputProps, 'style' | 'onFocus' | 'onBlur'> & {
  label: string;
  icon: IconName;
  ref?: Ref<TextInputInstance>;
  /** Shown under the field in red; also turns the border red. */
  error?: string | null;
  /** Shown under the field when there is no error. */
  hint?: string;
};

/** Labelled input with a leading icon. Password fields get a show/hide button. */
export function IconTextField({
  label,
  icon,
  ref,
  error,
  hint,
  secureTextEntry,
  ...inputProps
}: IconTextFieldProps) {
  const theme = useTheme();
  const [focused, setFocused] = useState(false);
  const [revealed, setRevealed] = useState(false);
  const borderColor = error ? theme.danger : focused ? theme.primary : theme.outlineVariant;

  return (
    <View style={styles.container}>
      <ThemedText type="labelMd" themeColor="onSurface">
        {label}
      </ThemedText>
      <View
        style={[
          styles.field,
          {
            backgroundColor: theme.surfaceLowest,
            borderColor,
            borderWidth: focused || error ? 1.5 : 1,
          },
        ]}>
        <Icon name={icon} size={20} color={focused ? theme.primary : theme.onSurfaceVariant} />
        <TextInput
          ref={ref}
          aria-label={label}
          aria-invalid={!!error}
          placeholder={label}
          placeholderTextColor={`${theme.onSurfaceVariant}99`}
          selectionColor={theme.primary}
          secureTextEntry={secureTextEntry && !revealed}
          {...inputProps}
          onFocus={() => setFocused(true)}
          onBlur={() => setFocused(false)}
          style={[styles.input, { color: theme.onSurface }]}
        />
        {secureTextEntry && (
          <Pressable
            role="button"
            aria-label={revealed ? 'Şifreyi gizle' : 'Şifreyi göster'}
            onPress={() => setRevealed(!revealed)}
            hitSlop={10}>
            <Icon
              name={revealed ? 'visibility_off' : 'visibility'}
              size={20}
              color={theme.onSurfaceVariant}
            />
          </Pressable>
        )}
      </View>
      {error ? (
        <ThemedText type="bodySm" themeColor="danger" role="alert">
          {error}
        </ThemedText>
      ) : (
        hint && (
          <ThemedText type="bodySm" themeColor="onSurfaceVariant">
            {hint}
          </ThemedText>
        )
      )}
    </View>
  );
}

const styles = StyleSheet.create({
  container: {
    gap: 6,
  },
  field: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 12,
    height: 52,
    paddingHorizontal: 16,
    borderRadius: Radius.lg,
  },
  input: {
    flex: 1,
    height: '100%',
    padding: 0,
    fontFamily: 'Lato_400Regular',
    fontSize: 16,
    outlineWidth: 0,
  },
});
