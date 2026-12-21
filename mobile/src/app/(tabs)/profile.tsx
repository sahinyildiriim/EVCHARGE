import { router, type Href } from 'expo-router';
import { Fragment, useState } from 'react';
import { StyleSheet, View } from 'react-native';

import { ActionSheet } from '@/components/action-sheet';
import { Card } from '@/components/card';
import { Icon, type IconName } from '@/components/icon';
import { IconButton } from '@/components/icon-button';
import { Divider, ListRow } from '@/components/list-row';
import { TabScreen } from '@/components/tab-screen';
import { ThemedText } from '@/components/themed-text';
import { useAuth, useUser } from '@/hooks/use-auth';
import { useTheme } from '@/hooks/use-theme';

type Shortcut = { icon: IconName; label: string; href: Href };

// Grouped by what the user is doing, like the settings screens they already know.
const SECTIONS: { title: string; items: Shortcut[] }[] = [
  {
    title: 'Şarj ve ödeme',
    items: [
      { icon: 'directions_car', label: 'Araçlarım', href: '/vehicles' },
      { icon: 'credit_card', label: 'Ödeme yöntemleri', href: '/payment-methods' },
      { icon: 'receipt_long', label: 'Fatura bilgileri', href: '/billing' },
      { icon: 'nfc', label: 'RFID kartlarım', href: '/rfid-cards' },
    ],
  },
  {
    title: 'Etkinlik',
    items: [
      { icon: 'calendar_month', label: 'Randevularım', href: '/appointments' },
      { icon: 'history', label: 'Şarj geçmişi', href: '/charging-history' },
      { icon: 'monitoring', label: 'Şarj istatistikleri', href: '/statistics' },
      { icon: 'local_offer', label: 'Kampanyalar', href: '/campaigns' },
      { icon: 'groups', label: 'Topluluklar', href: '/communities' },
    ],
  },
  {
    title: 'Destek',
    items: [
      { icon: 'help', label: 'Yardım merkezi', href: '/support' },
      { icon: 'description', label: 'Sözleşmeler', href: '/agreements' },
    ],
  },
];

export default function ProfileScreen() {
  const theme = useTheme();
  const user = useUser();
  const { logout } = useAuth();
  const [confirmLogout, setConfirmLogout] = useState(false);

  return (
    <TabScreen
      title="Hesap"
      action={
        <IconButton
          variant="plain"
          icon="settings"
          label="Ayarlar"
          onPress={() => router.push('/settings')}
        />
      }>
      <Card
        aria-label="Profili düzenle"
        onPress={() => router.push('/edit-profile')}
        style={styles.user}>
        <View style={[styles.avatar, { backgroundColor: theme.accentTint }]}>
          <ThemedText type="headlineMd" themeColor="accent">
            {user.fullName.trim()[0]?.toLocaleUpperCase('tr') ?? '?'}
          </ThemedText>
        </View>
        <View style={styles.grow}>
          <ThemedText type="titleLg">{user.fullName}</ThemedText>
          <ThemedText themeColor="onSurfaceVariant" numberOfLines={1}>
            {user.email || user.phone}
          </ThemedText>
        </View>
        <Icon name="chevron_right" size={20} color={theme.onSurfaceVariant} />
      </Card>

      {SECTIONS.map((section) => (
        <View key={section.title} style={styles.section}>
          <ThemedText type="eyebrow" themeColor="onSurfaceVariant" style={styles.sectionTitle}>
            {section.title}
          </ThemedText>
          <Card style={styles.list}>
            {section.items.map((item, index) => (
              <Fragment key={item.label}>
                {index > 0 && <Divider />}
                <ListRow
                  icon={item.icon}
                  title={item.label}
                  onPress={() => router.navigate(item.href)}
                />
              </Fragment>
            ))}
          </Card>
        </View>
      ))}

      <Card style={styles.list}>
        <ListRow icon="logout" title="Çıkış yap" danger onPress={() => setConfirmLogout(true)} />
      </Card>

      <ThemedText type="bodySm" themeColor="onSurfaceVariant" style={styles.footer}>
        EVCharge · Sürüm 1.0.0
      </ThemedText>

      <ActionSheet
        visible={confirmLogout}
        title="Çıkış yapılsın mı?"
        message="Tekrar giriş yapana kadar randevu alamazsınız."
        actions={[
          {
            label: 'Çıkış yap',
            icon: 'logout',
            destructive: true,
            // The sign-in guard returns to the login screen.
            onPress: () => logout(),
          },
        ]}
        onClose={() => setConfirmLogout(false)}
      />
    </TabScreen>
  );
}

const styles = StyleSheet.create({
  user: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 14,
  },
  avatar: {
    width: 52,
    height: 52,
    alignItems: 'center',
    justifyContent: 'center',
    borderRadius: 26,
  },
  grow: {
    flex: 1,
  },
  section: {
    gap: 6,
    marginTop: 8,
  },
  sectionTitle: {
    paddingHorizontal: 4,
  },
  list: {
    paddingVertical: 2,
  },
  footer: {
    marginTop: 8,
    textAlign: 'center',
  },
});
