import { router } from 'expo-router';
import { useRef, useState } from 'react';
import {
  KeyboardAvoidingView,
  Platform,
  ScrollView,
  StyleSheet,
  View,
  type TextInputInstance,
} from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';

import { Button } from '@/components/button';
import { EVChargeLogo } from '@/components/ev-charge-logo';
import { IconTextField } from '@/components/icon-text-field';
import { ThemedText } from '@/components/themed-text';
import { isEmail } from '@/constants/validation';
import { useAuth } from '@/hooks/use-auth';
import { useTheme } from '@/hooks/use-theme';
import { errorMessage } from '@/lib/api/client';

export default function LoginScreen() {
  const theme = useTheme();
  const insets = useSafeAreaInsets();
  const passwordRef = useRef<TextInputInstance>(null);
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  // Errors appear after the first attempt, not while the user is still typing.
  const [submitted, setSubmitted] = useState(false);
  const { login } = useAuth();
  const [busy, setBusy] = useState(false);
  const [serverError, setServerError] = useState<string | null>(null);

  const emailError = !email.trim()
    ? 'E-posta adresinizi girin.'
    : !isEmail(email)
      ? 'Geçerli bir e-posta adresi girin.'
      : null;
  const passwordError = password ? null : 'Şifrenizi girin.';

  const handleLogin = async () => {
    setSubmitted(true);
    if (emailError || passwordError || busy) return;
    setBusy(true);
    setServerError(null);
    try {
      await login(email, password);
      router.replace('/stations');
    } catch (error) {
      setServerError(errorMessage(error));
      setBusy(false);
    }
  };

  return (
    <KeyboardAvoidingView
      behavior={Platform.OS === 'ios' ? 'padding' : undefined}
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
            <ThemedText type="displayLg" role="heading" style={styles.center}>
              Tekrar hoş geldiniz
            </ThemedText>
            <ThemedText themeColor="onSurfaceVariant" style={styles.center}>
              Yakınınızdaki istasyonu kolayca keşfedin.
            </ThemedText>
          </View>

          <View style={styles.form}>
            <IconTextField
              label="E-posta"
              icon="mail"
              value={email}
              onChangeText={setEmail}
              error={submitted ? emailError : null}
              keyboardType="email-address"
              autoCapitalize="none"
              autoCorrect={false}
              autoComplete="email"
              textContentType="emailAddress"
              returnKeyType="next"
              submitBehavior="submit"
              onSubmitEditing={() => passwordRef.current?.focus()}
            />
            <View style={styles.passwordGroup}>
              <IconTextField
                ref={passwordRef}
                label="Şifre"
                icon="lock"
                value={password}
                onChangeText={setPassword}
                error={submitted ? passwordError : null}
                secureTextEntry
                autoCapitalize="none"
                autoComplete="current-password"
                textContentType="password"
                returnKeyType="go"
                onSubmitEditing={handleLogin}
              />
              <ThemedText
                type="labelMd"
                themeColor="primary"
                role="link"
                onPress={() => router.push('/forgot-password')}
                style={styles.forgot}>
                Şifremi unuttum
              </ThemedText>
            </View>
            {serverError && (
              <ThemedText type="bodySm" themeColor="danger" role="alert">
                {serverError}
              </ThemedText>
            )}
            <Button
              label={busy ? 'Giriş yapılıyor…' : 'Giriş yap'}
              disabled={busy}
              onPress={handleLogin}
            />
          </View>

          <View style={styles.footer}>
            <ThemedText themeColor="onSurfaceVariant" style={styles.center}>
              Hesabınız yok mu?{' '}
              <ThemedText
                type="labelLg"
                themeColor="primary"
                role="link"
                onPress={() => router.push('/register')}>
                Kayıt olun
              </ThemedText>
            </ThemedText>
            <ThemedText type="bodySm" themeColor="onSurfaceVariant" style={styles.center}>
              Devam ederek{' '}
              <ThemedText
                type="bodySm"
                themeColor="primary"
                role="link"
                onPress={() => router.push('/agreements')}
                style={styles.legalLink}>
                kullanım koşullarımızı
              </ThemedText>{' '}
              kabul etmiş olursunuz.
            </ThemedText>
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
    maxWidth: 400,
    alignSelf: 'center',
    alignItems: 'center',
    gap: 28,
  },
  heading: {
    alignItems: 'center',
    gap: 8,
  },
  center: {
    textAlign: 'center',
  },
  form: {
    alignSelf: 'stretch',
    gap: 16,
  },
  passwordGroup: {
    gap: 10,
  },
  forgot: {
    alignSelf: 'flex-end',
    paddingVertical: 4,
  },
  footer: {
    alignItems: 'center',
    gap: 14,
  },
  legalLink: {
    fontFamily: 'Lato_700Bold',
    textDecorationLine: 'underline',
  },
});
