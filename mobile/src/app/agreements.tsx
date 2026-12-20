import { Fragment } from 'react';
import { StyleSheet } from 'react-native';

import { AccordionItem } from '@/components/accordion';
import { Card } from '@/components/card';
import type { IconName } from '@/components/icon';
import { Divider } from '@/components/list-row';
import { StackScreen } from '@/components/stack-screen';
import { ThemedText } from '@/components/themed-text';

// Placeholder summaries; the legal texts will come from the backend.
const AGREEMENTS: { icon: IconName; title: string; body: string }[] = [
  {
    icon: 'description',
    title: 'Kullanım Koşulları',
    body: 'EVCharge uygulamasını kullanarak istasyon bulma, randevu alma ve şarj ödemesi hizmetlerinden yararlanırsınız. Randevular başlangıçtan 1 saat öncesine kadar ücretsiz iptal edilebilir; daha geç iptallerde ve gelinmeyen randevularda hizmet bedeli yansıtılabilir.',
  },
  {
    icon: 'shield',
    title: 'KVKK Aydınlatma Metni',
    body: 'Ad, iletişim, araç ve şarj geçmişi bilgileriniz 6698 sayılı Kişisel Verilerin Korunması Kanunu kapsamında, yalnızca hizmetin sunulması, faturalandırma ve yasal yükümlülükler için işlenir. Verilerinize erişim, düzeltme ve silme talebinizi Yardım Merkezi üzerinden iletebilirsiniz.',
  },
  {
    icon: 'verified_user',
    title: 'Gizlilik Politikası',
    body: 'Konum bilginiz yalnızca uygulama açıkken ve izin verdiğinizde yakındaki istasyonları sıralamak için kullanılır. Ödeme kartı bilgileriniz ödeme kuruluşu tarafından saklanır; EVCharge kart numaranızın tamamını görmez.',
  },
  {
    icon: 'mail',
    title: 'Ticari Elektronik İleti Onayı',
    body: 'Kampanya ve fırsat bildirimlerini almayı Ayarlar ekranından istediğiniz zaman açıp kapatabilirsiniz.',
  },
];

export default function AgreementsScreen() {
  return (
    <StackScreen title="Sözleşmeler" backHref="/profile">
      <ThemedText type="bodyMd" themeColor="onSurfaceVariant">
        Kabul ettiğiniz sözleşmelerin özetleri. Ayrıntı için başlığa dokunun.
      </ThemedText>
      <Card style={styles.card}>
        {AGREEMENTS.map((agreement, index) => (
          <Fragment key={agreement.title}>
            {index > 0 && <Divider inset={false} />}
            <AccordionItem icon={agreement.icon} title={agreement.title} body={agreement.body} />
          </Fragment>
        ))}
      </Card>
    </StackScreen>
  );
}

const styles = StyleSheet.create({
  card: {
    paddingVertical: 4,
  },
});
