import { router } from 'expo-router';
import { useState } from 'react';
import { StyleSheet } from 'react-native';

import { Button } from '@/components/button';
import { EmptyState } from '@/components/empty-state';
import { IconTextField } from '@/components/icon-text-field';
import { StackScreen } from '@/components/stack-screen';
import { ThemedText } from '@/components/themed-text';
import { digitsOf, isEmail } from '@/constants/validation';
import { useAuth } from '@/hooks/use-auth';
import { errorMessage } from '@/lib/api/client';

const MIN_PASSWORD = 8;

/** Two steps: the e-mail gets a 6-digit code, then the code sets a new password. */
export default function ForgotPasswordScreen() {
  const { forgotPassword, resetPassword } = useAuth();
  const [step, setStep] = useState<'email' | 'code' | 'done'>('email');
  const [email, setEmail] = useState('');
  const [code, setCode] = useState('');
  const [password, setPassword] = useState('');
  const [submitted, setSubmitted] = useState(false);
  const [busy, setBusy] = useState(false);
  const [serverError, setServerError] = useState<string | null>(null);

  const emailError = isEmail(email) ? null : 'Geçerli bir e-posta adresi girin.';
  const codeError = code.length === 6 ? null : 'E-postadaki 6 haneli kodu girin.';
  const passwordError =
    password.length >= MIN_PASSWORD ? null : `Şifre en az ${MIN_PASSWORD} karakter olmalı.`;

  const run = async (action: () => Promise<void>) => {
    setBusy(true);
    setServerError(null);
    try {
      await action();
    } catch (error) {
      setServerError(errorMessage(error));
    } finally {
      setBusy(false);
    }
  };

  const send = () => {
    setSubmitted(true);
    if (emailError || busy) return;
    run(async () => {
      await forgotPassword(email);
      setSubmitted(false);
      setStep('code');
    });
  };

  const reset = () => {
    setSubmitted(true);
    if (codeError || passwordError || busy) return;
    run(async () => {
      await resetPassword(email, code, password);
      setStep('done');
    });
  };

  if (step === 'done') {
    return (
      <StackScreen title="Şifre Sıfırlama" backHref="/">
        <EmptyState
          icon="check_circle"
          title="Şifreniz değişti"
          message="Yeni şifrenizle giriş yapabilirsiniz. Diğer cihazlardaki oturumlar kapatıldı.">
          <Button variant="tonal" label="Girişe dön" onPress={() => router.dismissTo('/')} />
        </EmptyState>
      </StackScreen>
    );
  }

  const error = serverError && (
    <ThemedText type="bodySm" themeColor="danger" role="alert">
      {serverError}
    </ThemedText>
  );

  if (step === 'code') {
    return (
      <StackScreen
        title="Şifre Sıfırlama"
        backHref="/"
        footer={
          <Button
            label={busy ? 'Kaydediliyor…' : 'Şifreyi değiştir'}
            icon="check"
            disabled={busy}
            onPress={reset}
            style={styles.grow}
          />
        }>
        <ThemedText type="headlineMd">Kodu girin</ThemedText>
        <ThemedText themeColor="onSurfaceVariant">
          {email.trim()} adresi kayıtlıysa 6 haneli bir kod gönderdik. Kod birkaç dakika geçerlidir;
          gelen kutunuzda görünmüyorsa gereksiz klasörüne bakın.
        </ThemedText>
        <IconTextField
          label="Sıfırlama kodu"
          icon="verified_user"
          value={code}
          onChangeText={(value) => setCode(digitsOf(value).slice(0, 6))}
          error={submitted ? codeError : null}
          keyboardType="number-pad"
          autoComplete="one-time-code"
          textContentType="oneTimeCode"
          placeholder="000000"
          autoFocus
        />
        <IconTextField
          label="Yeni şifre"
          icon="lock"
          value={password}
          onChangeText={setPassword}
          error={submitted ? passwordError : null}
          hint={`En az ${MIN_PASSWORD} karakter`}
          secureTextEntry
          autoCapitalize="none"
          autoComplete="new-password"
          returnKeyType="go"
          onSubmitEditing={reset}
        />
        {error}
        <ThemedText
          type="labelMd"
          themeColor="primary"
          role="link"
          onPress={() => {
            setCode('');
            setStep('email');
          }}>
          Kodu tekrar gönder
        </ThemedText>
      </StackScreen>
    );
  }

  return (
    <StackScreen
      title="Şifre Sıfırlama"
      backHref="/"
      footer={
        <Button
          label={busy ? 'Gönderiliyor…' : 'Kod gönder'}
          icon="send"
          disabled={busy}
          onPress={send}
          style={styles.grow}
        />
      }>
      <ThemedText type="headlineMd">Şifrenizi mi unuttunuz?</ThemedText>
      <ThemedText themeColor="onSurfaceVariant">
        Hesabınıza kayıtlı e-posta adresini girin, yeni şifre belirlemeniz için size bir kod
        gönderelim.
      </ThemedText>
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
        returnKeyType="send"
        onSubmitEditing={send}
        autoFocus
      />
      {error}
    </StackScreen>
  );
}

const styles = StyleSheet.create({
  grow: {
    flex: 1,
  },
});
