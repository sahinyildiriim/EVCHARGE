import { SymbolView, type SymbolViewProps } from 'expo-symbols';
import { useState, type Ref } from 'react';
import {
  StyleSheet,
  Text,
  TextInput,
  View,
  type TextInputInstance,
  type TextInputProps,
} from 'react-native';

import { useTheme } from '@/hooks/use-theme';

type IconTextFieldProps = Omit<TextInputProps, 'style' | 'onFocus' | 'onBlur'> & {
  label: string;
  icon: SymbolViewProps['name'];
  ref?: Ref<TextInputInstance>;
};

export function IconTextField({ label, icon, ref, ...inputProps }: IconTextFieldProps) {
  const theme = useTheme();
  const [focused, setFocused] = useState(false);

  return (
    <View style={styles.container}>
      <Text style={[styles.label, { color: theme.onSurface }]}>{label}</Text>
      <View
        style={[
          styles.field,
          {
            backgroundColor: theme.surfaceLowest,
            borderColor: focused ? theme.primary : theme.outlineVariant,
          },
        ]}>
        <SymbolView name={icon} size={20} tintColor={theme.onSurfaceVariant} />
        <TextInput
          ref={ref}
          aria-label={label}
          placeholder={label}
          placeholderTextColor={theme.onSurfaceVariant}
          {...inputProps}
          onFocus={() => setFocused(true)}
          onBlur={() => setFocused(false)}
          style={[styles.input, { color: theme.onSurface }]}
        />
      </View>
    </View>
  );
}

const styles = StyleSheet.create({
  container: {
    gap: 4,
  },
  label: {
    fontFamily: 'Lato_700Bold',
    fontSize: 13,
    lineHeight: 18,
    letterSpacing: 0.1,
  },
  field: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 12,
    height: 48,
    paddingHorizontal: 16,
    borderWidth: 1,
    borderRadius: 16,
  },
  input: {
    flex: 1,
    height: '100%',
    padding: 0,
    fontFamily: 'Lato_400Regular',
    fontSize: 15,
    outlineWidth: 0,
  },
});
