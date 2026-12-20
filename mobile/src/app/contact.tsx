import { Linking, StyleSheet } from 'react-native';

import { Card } from '@/components/card';
import { Divider, ListRow } from '@/components/list-row';
import { StackScreen } from '@/components/stack-screen';
import { ThemedText } from '@/components/themed-text';
import { CONTACT, telUrl } from '@/constants/contact';

export default function ContactScreen() {
  return (
    <StackScreen title="İletişim Bilgileri" backHref="/support">
      <ThemedText type="bodyMd" themeColor="onSurfaceVariant">
        Bize dilediğiniz kanaldan ulaşabilirsiniz. Satıra dokunarak arayabilir, e-posta gönderebilir
        ya da yol tarifi alabilirsiniz.
      </ThemedText>
      <Card style={styles.card}>
        <ListRow
          icon="call"
          title="Çağrı merkezi"
          subtitle={CONTACT.phone}
          onPress={() => Linking.openURL(telUrl(CONTACT.phone))}
        />
        <Divider />
        <ListRow
          icon="mail"
          title="E-posta"
          subtitle={CONTACT.email}
          onPress={() => Linking.openURL(`mailto:${CONTACT.email}`)}
        />
        <Divider />
        <ListRow
          icon="business"
          title="Genel merkez"
          subtitle={CONTACT.address}
          onPress={() =>
            Linking.openURL(
              `https://www.google.com/maps/search/?api=1&query=${encodeURIComponent(CONTACT.address)}`,
            )
          }
        />
        <Divider />
        <ListRow icon="schedule" title="Çalışma saatleri" subtitle={CONTACT.hours} />
      </Card>
    </StackScreen>
  );
}

const styles = StyleSheet.create({
  card: {
    paddingVertical: 4,
  },
});
