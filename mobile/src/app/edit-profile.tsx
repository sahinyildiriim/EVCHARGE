import { router } from 'expo-router';
import { useState } from 'react';
import { StyleSheet, View } from 'react-native';

import { Button } from '@/components/button';
import { IconTextField } from '@/components/icon-text-field';
import { StackScreen } from '@/components/stack-screen';
import { ThemedText } from '@/components/themed-text';
import { formatPhone, isEmail, isPhone } from '@/constants/validation';
import { useAuth, useUser } from '@/hooks/use-auth';
import { useTheme } from '@/hooks/use-theme';
import { useToast } from '@/hooks/use-toast';
import { errorMessage } from '@/lib/api/client';

export default function EditProfileScreen() {
  const theme = useTheme();
  const user = useUser();
  const { updateProfile } = useAuth();
  const showToast = useToast();
  const [name, setName] = useState(user.fullName);
  const [email, setEmail] = useState(user.email);
  const [phone, setPhone] = useState(formatPhone(user.phone ?? ''));
  const [busy, setBusy] = useState(false);
  const [serverError, setServerError] = useState<string | null>(null);

  const valid = name.trim() !== '' && isEmail(email) && isPhone(phone);

  const save = async () => {
    if (!valid || busy) return;
    setBusy(true);
    setServerError(null);
    try {
      await updateProfile({
        fullName: name.trim(),
        email: email.trim(),
        phone: phone.trim() || null,
      });
      showToast('Profiliniz güncellendi');
      router.back();
    } catch (error) {
      setServerError(errorMessage(error));
      setBusy(false);
    }
  };

  return (
    <StackScreen
      title="Kişisel Bilgiler"
      backHref="/profile"
      footer={
        <Button
          label={busy ? 'Kaydediliyor…' : 'Kaydet'}
          icon="check"
          disabled={!valid || busy}
          onPress={save}
          style={styles.grow}
        />
      }>
      <View style={styles.avatarRow}>
        <View style={[styles.avatar, { backgroundColor: theme.accentTint }]}>
          <ThemedText type="displayLg" themeColor="accent">
            {name.trim()[0]?.toLocaleUpperCase('tr') ?? '?'}
          </ThemedText>
        </View>
      </View>

      <IconTextField
        label="Ad soyad"
        icon="person"
        value={name}
        onChangeText={setName}
        autoComplete="name"
      />
      <IconTextField
        label="E-posta"
        icon="mail"
        value={email}
        onChangeText={setEmail}
        error={email !== '' && !isEmail(email) ? 'Geçerli bir e-posta adresi girin.' : null}
        keyboardType="email-address"
        autoCapitalize="none"
        autoComplete="email"
      />
      <IconTextField
        label="Telefon"
        icon="phone"
        value={phone}
        onChangeText={(text) => setPhone(formatPhone(text))}
        error={isPhone(phone) ? null : "+90'dan sonra 10 haneli numara girin."}
        keyboardType="phone-pad"
        autoComplete="tel"
        // "+90 555 123 45 67"; the formatting already stops at 10 digits.
        maxLength={17}
        placeholder="+90 5xx xxx xx xx"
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
  avatarRow: {
    alignItems: 'center',
    paddingVertical: 8,
  },
  avatar: {
    width: 88,
    height: 88,
    alignItems: 'center',
    justifyContent: 'center',
    borderRadius: 44,
  },
});
