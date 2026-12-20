import Constants from 'expo-constants';
import { router, type Href } from 'expo-router';
import { useState } from 'react';
import { Linking, Pressable, StyleSheet, View } from 'react-native';

import { ActionSheet } from '@/components/action-sheet';
import { Card } from '@/components/card';
import { Icon, type IconName } from '@/components/icon';
import { IconTile } from '@/components/icon-tile';
import { StackScreen } from '@/components/stack-screen';
import { ThemedText } from '@/components/themed-text';
import { CONTACT, telUrl } from '@/constants/contact';
import { useTheme } from '@/hooks/use-theme';

/** A row opens its screen, or the call sheet when it has no `href`. */
type Item = { icon: IconName; title: string; description: string; href?: Href };

const ITEMS: Item[] = [
  {
    icon: 'send',
    title: 'Destek Talebi Oluştur',
    description: 'Sorununuzu bize yazın',
    href: '/support-request',
  },
  { icon: 'call', title: 'Çağrı Merkezine Ulaş', description: 'Şarj sırasında anlık destek, 7/24' },
  {
    icon: 'contact_mail',
    title: 'İletişim Bilgileri',
    description: 'Adres, e-posta ve telefon',
    href: '/contact',
  },
  {
    icon: 'help',
    title: 'Sık Sorulan Sorular',
    description: 'En çok merak edilenler',
    href: '/faq',
  },
  {
    icon: 'play_circle',
    title: 'Nasıl Şarj Ederim?',
    description: 'Adım adım rehber',
    href: '/how-to-charge',
  },
];

export default function SupportScreen() {
  const theme = useTheme();
  const [calling, setCalling] = useState(false);

  return (
    <StackScreen title="Yardım Merkezi" backHref="/profile">
      <View style={styles.intro}>
        <IconTile icon="support_agent" size={64} iconSize={30} />
        <ThemedText type="headlineMd" themeColor="onSurface" style={styles.center}>
          Size nasıl yardımcı olabiliriz?
        </ThemedText>
        <ThemedText type="bodyMd" themeColor="onSurfaceVariant" style={styles.center}>
          Şarj, randevu ve ödemelerle ilgili tüm sorularınız için buradayız.
        </ThemedText>
      </View>

      {ITEMS.map((item) => (
        <Pressable
          key={item.title}
          role="button"
          onPress={() => (item.href ? router.push(item.href) : setCalling(true))}
          style={({ pressed }) => pressed && styles.pressed}>
          <Card style={styles.row}>
            <IconTile icon={item.icon} size={44} iconSize={20} />
            <View style={styles.rowText}>
              <ThemedText type="titleMd" themeColor="onSurface">
                {item.title}
              </ThemedText>
              <ThemedText type="bodySm" themeColor="onSurfaceVariant">
                {item.description}
              </ThemedText>
            </View>
            <Icon name="chevron_right" size={22} color={theme.onSurfaceVariant} />
          </Card>
        </Pressable>
      ))}

      <ThemedText type="monoMd" themeColor="onSurfaceVariant" style={styles.center}>
        Versiyon {Constants.expoConfig?.version ?? '–'}
      </ThemedText>

      <ActionSheet
        visible={calling}
        title="Çağrı merkezi"
        message={`${CONTACT.phone} · 7/24 destek hattı`}
        actions={[
          {
            label: `${CONTACT.phone} numarasını ara`,
            icon: 'call',
            onPress: () => Linking.openURL(telUrl(CONTACT.phone)),
          },
        ]}
        onClose={() => setCalling(false)}
      />
    </StackScreen>
  );
}

const styles = StyleSheet.create({
  intro: {
    alignItems: 'center',
    gap: 8,
    paddingVertical: 8,
  },
  center: {
    textAlign: 'center',
  },
  row: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 12,
  },
  rowText: {
    flex: 1,
  },
  pressed: {
    opacity: 0.7,
  },
});
