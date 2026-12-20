import { router } from 'expo-router';
import { useRef, useState } from 'react';
import { StyleSheet, type TextInputInstance } from 'react-native';

import { Button } from '@/components/button';
import { IconTextField } from '@/components/icon-text-field';
import { StackScreen } from '@/components/stack-screen';
import { ThemedText } from '@/components/themed-text';
import { useAuth } from '@/hooks/use-auth';
import { useToast } from '@/hooks/use-toast';
import { errorMessage } from '@/lib/api/client';

const MIN_PASSWORD = 8;

export default function ChangePasswordScreen() {
  const { changePassword } = useAuth();
  const showToast = useToast();
  const nextRef = useRef<TextInputInstance>(null);
  const repeatRef = useRef<TextInputInstance>(null);
  const [current, setCurrent] = useState('');
  const [next, setNext] = useState('');
  const [repeat, setRepeat] = useState('');
  const [busy, setBusy] = useState(false);
  const [serverError, setServerError] = useState<string | null>(null);

  const nextError =
    next !== '' && next.length < MIN_PASSWORD ? `Şifre en az ${MIN_PASSWORD} karakter olmalı.` : null;
  const repeatError = repeat !== '' && repeat !== next ? 'Şifreler eşleşmiyor.' : null;
  const valid = current !== '' && next.length >= MIN_PASSWORD && repeat === next;

  const save = async () => {
    if (!valid || busy) return;
    setBusy(true);
    setServerError(null);
    try {
      await changePassword(current, next);
      showToast('Şifreniz değişti');
      router.back();
    } catch (error) {
      setServerError(errorMessage(error));
      setBusy(false);
    }
  };

  return (
    <StackScreen
      title="Şifreyi Değiştir"
      backHref="/settings"
      footer={
        <Button
          label={busy ? 'Kaydediliyor…' : 'Kaydet'}
          icon="check"
          disabled={!valid || busy}
          onPress={save}
          style={styles.grow}
        />
      }>
      <ThemedText themeColor="onSurfaceVariant">
        Şifreniz değişince diğer cihazlardaki oturumlarınız kapatılır.
      </ThemedText>
      <IconTextField
        label="Mevcut şifre"
        icon="lock"
        value={current}
        onChangeText={setCurrent}
        secureTextEntry
        autoCapitalize="none"
        autoComplete="current-password"
        returnKeyType="next"
        submitBehavior="submit"
        onSubmitEditing={() => nextRef.current?.focus()}
      />
      <IconTextField
        ref={nextRef}
        label="Yeni şifre"
        icon="lock"
        value={next}
        onChangeText={setNext}
        error={nextError}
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
        label="Yeni şifre tekrar"
        icon="lock"
        value={repeat}
        onChangeText={setRepeat}
        error={repeatError}
        secureTextEntry
        autoCapitalize="none"
        autoComplete="new-password"
        returnKeyType="go"
        onSubmitEditing={save}
      />
      {serverError && (
        <ThemedText type="bodySm" themeColor="danger" role="alert">
          {serverError}
        </ThemedText>
      )}
    </StackScreen>
  );
}

const styles = StyleSheet.create({
  grow: {
    flex: 1,
  },
});
