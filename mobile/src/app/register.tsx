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
import { OptionRow } from '@/components/option-row';
import { ThemedText } from '@/components/themed-text';
import { isEmail } from '@/constants/validation';
import { useAuth } from '@/hooks/use-auth';
import { useTheme } from '@/hooks/use-theme';
import { useToast } from '@/hooks/use-toast';
import { errorMessage } from '@/lib/api/client';

const MIN_PASSWORD = 8;

export default function RegisterScreen() {
  const theme = useTheme();
  const insets = useSafeAreaInsets();
  const { register: createAccount } = useAuth();
  const [busy, setBusy] = useState(false);
  const [serverError, setServerError] = useState<string | null>(null);
  const showToast = useToast();
  const emailRef = useRef<TextInputInstance>(null);
  const passwordRef = useRef<TextInputInstance>(null);
  const repeatRef = useRef<TextInputInstance>(null);
  const [name, setName] = useState('');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [repeat, setRepeat] = useState('');
  const [accepted, setAccepted] = useState(false);

  // Each field explains itself once something is typed into it.
  const emailError = email !== '' && !isEmail(email) ? 'Geçerli bir e-posta adresi girin.' : null;
  const passwordError =
    password !== '' && password.length < MIN_PASSWORD
      ? `Şifre en az ${MIN_PASSWORD} karakter olmalı.`
      : null;
  const repeatError = repeat !== '' && repeat !== password ? 'Şifreler eşleşmiyor.' : null;
  const valid =
    name.trim() !== '' &&
    isEmail(email) &&
    password.length >= MIN_PASSWORD &&
    repeat === password &&
    accepted;

  const register = async () => {
    if (!valid || busy) return;
    setBusy(true);
    setServerError(null);
    try {
      await createAccount({ fullName: name, email, password });
      showToast(`Hoş geldiniz, ${name.trim().split(' ')[0]}!`);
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
            <ThemedText
              type="displayLg"
              themeColor="onSurface"
              role="heading"
              style={styles.center}>
              Aramıza katılın
            </ThemedText>
            <ThemedText type="bodyMd" themeColor="onSurfaceVariant" style={styles.center}>
              Randevu almak ve ödemeleri yönetmek için hesap oluşturun.
            </ThemedText>
          </View>

          <View style={styles.form}>
            <IconTextField
              label="Ad soyad"
              icon="person"
              value={name}
              onChangeText={setName}
              autoComplete="name"
              returnKeyType="next"
              submitBehavior="submit"
              onSubmitEditing={() => emailRef.current?.focus()}
            />
            <IconTextField
              ref={emailRef}
              label="E-posta"
              icon="mail"
              value={email}
              onChangeText={setEmail}
              error={emailError}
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
              icon="lock"
              value={password}
              onChangeText={setPassword}
              error={passwordError}
              hint={`En az ${MIN_PASSWORD} karakter`}
              secureTextEntry
              autoCapitalize="none"
              autoComplete="new-password"
              returnKeyType="next"
              submitBehavior="submit"
              onSubmitEditing={() => repeatRef.current?.focus()}
            />
            <IconTextField
              ref={repeatRef}
              label="Şifre tekrar"
              icon="lock"
              value={repeat}
              onChangeText={setRepeat}
              error={repeatError}
              secureTextEntry
              autoCapitalize="none"
              autoComplete="new-password"
              returnKeyType="go"
              onSubmitEditing={register}
            />
            <OptionRow
              kind="checkbox"
              label="Kullanım koşullarını ve KVKK aydınlatma metnini okudum, kabul ediyorum."
              selected={accepted}
              onPress={() => setAccepted(!accepted)}
            />
            <ThemedText
              type="labelMd"
              themeColor="primary"
              role="link"
              onPress={() => router.push('/agreements')}>
              Sözleşmeleri oku
            </ThemedText>
            {serverError && (
              <ThemedText type="bodySm" themeColor="danger" role="alert">
                {serverError}
              </ThemedText>
            )}
            <Button
              label={busy ? 'Hesap oluşturuluyor…' : 'Kayıt Ol'}
              icon="arrow_forward"
              disabled={!valid || busy}
              onPress={register}
            />
          </View>

          <ThemedText type="bodyMd" themeColor="onSurfaceVariant" style={styles.center}>
            Zaten hesabınız var mı?{' '}
            <ThemedText
              type="labelMd"
              themeColor="primary"
              role="link"
              onPress={() => (router.canGoBack() ? router.back() : router.replace('/'))}>
              Giriş yapın
            </ThemedText>
          </ThemedText>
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
  center: {
    textAlign: 'center',
  },
  form: {
    alignSelf: 'stretch',
    gap: 16,
  },
});
