import { router } from 'expo-router';
import { SymbolView } from 'expo-symbols';
import { useRef } from 'react';
import {
  KeyboardAvoidingView,
  Pressable,
  ScrollView,
  StyleSheet,
  Text,
  type TextInputInstance,
  View,
} from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';

import { EVChargeLogo } from '@/components/ev-charge-logo';
import { IconTextField } from '@/components/icon-text-field';
import { useTheme } from '@/hooks/use-theme';

export default function LoginScreen() {
  const theme = useTheme();
  const insets = useSafeAreaInsets();
  const passwordRef = useRef<TextInputInstance>(null);

  // TODO: authenticate against the backend once it has a login endpoint.
  const handleLogin = () => router.replace('/home');

  return (
    <KeyboardAvoidingView
      behavior="padding"
      style={[styles.screen, { backgroundColor: theme.surface }]}>
      <ScrollView
        keyboardShouldPersistTaps="handled"
        contentContainerStyle={[
          styles.scrollContent,
          { paddingTop: insets.top + 24, paddingBottom: insets.bottom + 24 },
        ]}>
        <View style={styles.content}>
          <EVChargeLogo />

          <View style={styles.heading}>
            <Text style={[styles.eyebrow, { color: theme.primary }]}>
              ELEKTRİKLİ SÜRÜŞÜNÜZÜN YENİ DURAĞI
            </Text>
            <Text role="heading" style={[styles.title, { color: theme.onSurface }]}>
              Tekrar hoş geldiniz
            </Text>
            <Text style={[styles.body, { color: theme.onSurfaceVariant }]}>
              Yakınınızdaki istasyonu kolayca keşfedin.
            </Text>
          </View>

          <View style={styles.form}>
            <IconTextField
              label="E-posta"
              icon={{ ios: 'envelope', android: 'mail', web: 'mail' }}
              keyboardType="email-address"
              autoCapitalize="none"
              autoCorrect={false}
              autoComplete="email"
              returnKeyType="next"
              submitBehavior="submit"
              onSubmitEditing={() => passwordRef.current?.focus()}
            />
            <IconTextField
              ref={passwordRef}
              label="Şifre"
              icon={{ ios: 'lock', android: 'lock', web: 'lock' }}
              secureTextEntry
              autoCapitalize="none"
              autoComplete="current-password"
              returnKeyType="go"
              onSubmitEditing={handleLogin}
            />
            <Pressable
              role="button"
              onPress={handleLogin}
              style={({ pressed }) => [styles.button, pressed && styles.buttonPressed]}>
              <Text style={styles.buttonLabel}>Giriş Yap</Text>
              <SymbolView
                name={{ ios: 'arrow.right', android: 'arrow_forward', web: 'arrow_forward' }}
                size={20}
                tintColor="#FFFFFF"
              />
            </Pressable>
          </View>

          <View style={styles.footer}>
            {/* TODO: link "Kayıt olun" to the sign-up screen once it exists. */}
            <Text style={[styles.body, { color: theme.onSurfaceVariant }]}>
              Hesabınız yok mu?{' '}
              <Text style={[styles.signUp, { color: theme.primary }]}>Kayıt olun</Text>
            </Text>
            <Text style={[styles.legal, { color: theme.onSurfaceVariant }]}>
              Devam ederek kullanım koşullarımızı kabul etmiş olursunuz.
            </Text>
          </View>
        </View>
      </ScrollView>
    </KeyboardAvoidingView>
  );
}

const styles = StyleSheet.create({
  screen: {
    flex: 1,
  },
  scrollContent: {
    flexGrow: 1,
    justifyContent: 'center',
    paddingHorizontal: 20,
  },
  content: {
    width: '100%',
    maxWidth: 384,
    alignSelf: 'center',
    alignItems: 'center',
    gap: 24,
  },
  heading: {
    alignItems: 'center',
    gap: 8,
  },
  eyebrow: {
    fontFamily: 'Lato_700Bold',
    fontSize: 11,
    lineHeight: 14,
    letterSpacing: 1.1,
    textAlign: 'center',
  },
  title: {
    fontFamily: 'Poppins_700Bold',
    fontSize: 28,
    lineHeight: 34,
    letterSpacing: -0.5,
    textAlign: 'center',
  },
  body: {
    fontFamily: 'Lato_400Regular',
    fontSize: 14,
    lineHeight: 20,
    textAlign: 'center',
  },
  form: {
    alignSelf: 'stretch',
    gap: 16,
  },
  button: {
    marginTop: 8,
    paddingVertical: 16,
    paddingHorizontal: 20,
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'center',
    gap: 8,
    borderRadius: 16,
    backgroundColor: '#B6132F',
    backgroundImage: 'linear-gradient(to right, #B6132F, #D93245)',
    boxShadow: '0 4px 6px rgba(0, 0, 0, 0.1)',
  },
  buttonPressed: {
    opacity: 0.95,
    transform: [{ scale: 0.99 }],
  },
  buttonLabel: {
    fontFamily: 'Lato_700Bold',
    fontSize: 15,
    lineHeight: 20,
    color: '#FFFFFF',
  },
  footer: {
    alignItems: 'center',
    gap: 16,
  },
  signUp: {
    fontFamily: 'Lato_700Bold',
    fontSize: 13,
  },
  legal: {
    fontFamily: 'Lato_400Regular',
    fontSize: 12,
    lineHeight: 16,
    textAlign: 'center',
  },
});
