import { router } from 'expo-router';
import { Fragment } from 'react';
import { StyleSheet } from 'react-native';

import { AccordionItem } from '@/components/accordion';
import { Button } from '@/components/button';
import { Card } from '@/components/card';
import { Divider } from '@/components/list-row';
import { StackScreen } from '@/components/stack-screen';
import { ThemedText } from '@/components/themed-text';

const QUESTIONS = [
  {
    title: 'Randevumu nasıl iptal ederim?',
    body: 'Randevular sekmesinde ilgili randevunun altındaki "İptal et" butonuna dokunun. Başlangıçtan 1 saat öncesine kadar yapılan iptaller ücretsizdir.',
  },
  {
    title: 'Ücret nasıl hesaplanıyor?',
    body: 'Şarj ücreti, aracınıza aktarılan enerji (kWh) ile istasyonun kWh fiyatının çarpımıdır. Randevu ekranında gördüğünüz tutar bir tahmindir; asıl tutar şarj bittiğinde kesinleşir.',
  },
  {
    title: 'AC ve DC şarj arasındaki fark nedir?',
    body: 'AC (Type 2) soketler en fazla 22 kW verir ve uzun süreli park için uygundur. DC (CCS2, CHAdeMO) soketler çok daha hızlıdır; uygun araçlarda %80 doluluğa 20–40 dakikada ulaşılabilir.',
  },
  {
    title: 'İstasyon meşgul görünüyorsa ne yapmalıyım?',
    body: 'Filtrele ekranından "Müsait" seçeneğini işaretleyerek yalnızca boş istasyonları görebilir ya da uygun bir saat için randevu alabilirsiniz.',
  },
  {
    title: 'RFID kartımı kaybettim.',
    body: 'Hesap > RFID Kartlarım ekranından kartı hemen pasif yapın. Pasif kartla şarj başlatılamaz. Yeni kart için destek talebi oluşturabilirsiniz.',
  },
  {
    title: 'Faturamı nereden alırım?',
    body: 'Faturalar, Fatura Bilgilerim ekranında kayıtlı bilgilerle düzenlenir ve her şarjdan sonra e-posta adresinize gönderilir.',
  },
];

export default function FaqScreen() {
  return (
    <StackScreen title="Sık Sorulan Sorular" backHref="/support">
      <Card style={styles.card}>
        {QUESTIONS.map((question, index) => (
          <Fragment key={question.title}>
            {index > 0 && <Divider inset={false} />}
            <AccordionItem title={question.title} body={question.body} />
          </Fragment>
        ))}
      </Card>
      <ThemedText type="bodyMd" themeColor="onSurfaceVariant" style={styles.center}>
        Aradığınız cevabı bulamadınız mı?
      </ThemedText>
      <Button
        variant="tonal"
        label="Destek talebi oluştur"
        icon="send"
        onPress={() => router.push('/support-request')}
      />
    </StackScreen>
  );
}

const styles = StyleSheet.create({
  card: {
    paddingVertical: 4,
  },
  center: {
    textAlign: 'center',
  },
});
