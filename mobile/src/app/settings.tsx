import Constants from 'expo-constants';
import { router } from 'expo-router';
import { useState } from 'react';
import { StyleSheet, View } from 'react-native';

import { ActionSheet } from '@/components/action-sheet';
import { Button } from '@/components/button';
import { Card } from '@/components/card';
import { IconTextField } from '@/components/icon-text-field';
import { Divider, ListRow, SwitchRow } from '@/components/list-row';
import { SegmentedControl } from '@/components/segmented-control';
import { StackScreen } from '@/components/stack-screen';
import { ThemedText } from '@/components/themed-text';
import { useAccount, type Settings } from '@/hooks/use-account';
import { useAppearance, type AppearancePreference } from '@/hooks/use-appearance';
import { useAuth } from '@/hooks/use-auth';
import { useColorScheme } from '@/hooks/use-color-scheme';
import { useToast } from '@/hooks/use-toast';
import { errorMessage } from '@/lib/api/client';

const APPEARANCE_OPTIONS: { value: AppearancePreference; label: string }[] = [
  { value: 'light', label: 'Açık' },
  { value: 'dark', label: 'Koyu' },
  { value: 'system', label: 'Cihaz' },
];

export default function SettingsScreen() {
  const { settings, updateSettings: saveSettings } = useAccount();
  const { deleteAccount } = useAuth();
  const showToast = useToast();
  const scheme = useColorScheme();
  const { preference, setPreference } = useAppearance();
  const [confirmDelete, setConfirmDelete] = useState(false);
  // After the warning, the password is asked for again before the account goes.
  const [askPassword, setAskPassword] = useState(false);
  const [password, setPassword] = useState('');
  const [deleting, setDeleting] = useState(false);
  const [deleteError, setDeleteError] = useState<string | null>(null);

  const updateSettings = (changes: Partial<Settings>) =>
    saveSettings(changes).catch((error) => showToast(errorMessage(error), { tone: 'warning' }));

  const removeAccount = async () => {
    if (!password || deleting) return;
    setDeleting(true);
    setDeleteError(null);
    try {
      await deleteAccount(password);
      // The sign-in guard returns to the login screen.
    } catch (error) {
      setDeleteError(errorMessage(error));
      setDeleting(false);
    }
  };

  return (
    <StackScreen title="Ayarlar" backHref="/profile">
      <Label>Bildirimler</Label>
      <Card style={styles.card}>
        <SwitchRow
          icon="notifications"
          title="Anlık bildirimler"
          subtitle="Şarj durumu ve randevu hatırlatmaları"
          value={settings.pushNotifications}
          onValueChange={(pushNotifications) => updateSettings({ pushNotifications })}
        />
        <Divider />
        <SwitchRow
          icon="sms"
          title="SMS bildirimleri"
          subtitle="Randevu onayı ve iptalleri"
          value={settings.smsNotifications}
          onValueChange={(smsNotifications) => updateSettings({ smsNotifications })}
        />
        <Divider />
        <SwitchRow
          icon="local_offer"
          title="Kampanya e-postaları"
          subtitle="İndirim ve fırsatlardan haberdar olun"
          value={settings.campaignEmails}
          onValueChange={(campaignEmails) => updateSettings({ campaignEmails })}
        />
      </Card>

      <Label>Uygulama</Label>
      <Card style={styles.card}>
        <SwitchRow
          icon="location_on"
          title="Konumumu kullan"
          subtitle="Yakındaki istasyonları sıralamak için"
          value={settings.useLocation}
          onValueChange={(useLocation) => updateSettings({ useLocation })}
        />
        <Divider />
        <View style={styles.appearance}>
          <ListRow
            icon="dark_mode"
            title="Görünüm"
            subtitle={
              preference === 'system'
                ? `Cihaz ayarını izler · şu an ${scheme === 'dark' ? 'koyu' : 'açık'}`
                : undefined
            }
          />
          <SegmentedControl
            role="radio"
            options={APPEARANCE_OPTIONS}
            value={preference}
            onChange={setPreference}
          />
        </View>
        <Divider />
        <ListRow icon="language" title="Dil" subtitle="Türkçe" />
      </Card>

      <Label>Hesap</Label>
      <Card style={styles.card}>
        <ListRow
          icon="lock"
          title="Şifreyi değiştir"
          onPress={() => router.push('/change-password')}
        />
        <Divider />
        <ListRow
          icon="description"
          title="Sözleşmeler"
          onPress={() => router.push('/agreements')}
        />
        <Divider />
        <ListRow
          icon="delete"
          title="Hesabı sil"
          subtitle="Tüm verileriniz kalıcı olarak silinir"
          onPress={() => setConfirmDelete(true)}
        />
      </Card>

      {askPassword && (
        <Card style={styles.deleteCard}>
          <ThemedText type="titleMd">Hesabı silmek için şifrenizi girin</ThemedText>
          <IconTextField
            label="Şifre"
            icon="lock"
            value={password}
            onChangeText={setPassword}
            secureTextEntry
            autoCapitalize="none"
            autoComplete="current-password"
            autoFocus
            returnKeyType="go"
            onSubmitEditing={removeAccount}
          />
          {deleteError && (
            <ThemedText type="bodySm" themeColor="danger" role="alert">
              {deleteError}
            </ThemedText>
          )}
          <View style={styles.row}>
            <Button
              variant="outline"
              label="Vazgeç"
              onPress={() => {
                setAskPassword(false);
                setPassword('');
                setDeleteError(null);
              }}
              style={styles.grow}
            />
            <Button
              label={deleting ? 'Siliniyor…' : 'Hesabımı sil'}
              icon="delete"
              disabled={!password || deleting}
              onPress={removeAccount}
              style={styles.grow}
            />
          </View>
        </Card>
      )}

      <View style={styles.version}>
        <ThemedText type="monoMd" themeColor="onSurfaceVariant">
          Versiyon {Constants.expoConfig?.version ?? '–'}
        </ThemedText>
      </View>

      <ActionSheet
        visible={confirmDelete}
        title="Hesabınız silinsin mi?"
        message="Araçlarınız, randevularınız ve kayıtlı kartlarınız kalıcı olarak silinir. Bu işlem geri alınamaz."
        actions={[
          {
            label: 'Hesabımı sil',
            icon: 'delete',
            destructive: true,
            onPress: () => setAskPassword(true),
          },
        ]}
        onClose={() => setConfirmDelete(false)}
      />
    </StackScreen>
  );
}

function Label({ children }: { children: string }) {
  return (
    <ThemedText type="eyebrow" themeColor="onSurfaceVariant" style={styles.label}>
      {children}
    </ThemedText>
  );
}

const styles = StyleSheet.create({
  appearance: {
    paddingBottom: 12,
  },
  card: {
    paddingVertical: 4,
  },
  label: {
    marginTop: 8,
    marginBottom: -6,
    paddingHorizontal: 4,
  },
  version: {
    alignItems: 'center',
  },
  deleteCard: {
    gap: 12,
  },
  row: {
    flexDirection: 'row',
    gap: 10,
  },
  grow: {
    flex: 1,
  },
});
