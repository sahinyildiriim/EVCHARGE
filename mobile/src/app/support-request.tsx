import { router } from 'expo-router';
import { useState } from 'react';
import { Pressable, StyleSheet, TextInput, View } from 'react-native';

import { Button } from '@/components/button';
import { Card } from '@/components/card';
import { EmptyState } from '@/components/empty-state';
import { StackScreen } from '@/components/stack-screen';
import { ThemedText } from '@/components/themed-text';
import { useUser } from '@/hooks/use-auth';
import { Radius } from '@/constants/theme';
import { useTheme } from '@/hooks/use-theme';
import { errorMessage, post } from '@/lib/api/client';
import type { SupportRequestDto, SupportTopic } from '@/lib/api/types';

const TOPICS: { value: SupportTopic; label: string }[] = [
  { value: 'charging', label: 'Şarj sorunu' },
  { value: 'payment', label: 'Ödeme' },
  { value: 'appointment', label: 'Randevu' },
  { value: 'account', label: 'Hesap' },
  { value: 'other', label: 'Diğer' },
];
const MIN_LENGTH = 20;

export default function SupportRequestScreen() {
  const theme = useTheme();
  const user = useUser();
  const [topic, setTopic] = useState<SupportTopic | null>(null);
  const [message, setMessage] = useState('');
  const [focused, setFocused] = useState(false);
  const [ticket, setTicket] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [serverError, setServerError] = useState<string | null>(null);

  const valid = topic !== null && message.trim().length >= MIN_LENGTH;

  const send = async () => {
    if (!valid || busy) return;
    setBusy(true);
    setServerError(null);
    try {
      const request = await post<SupportRequestDto>('/api/support-requests', {
        topic,
        message: message.trim(),
      });
      setTicket(request.reference);
    } catch (e) {
      setServerError(errorMessage(e));
      setBusy(false);
    }
  };

  if (ticket !== null) {
    return (
      <StackScreen title="Destek Talebi" backHref="/support">
        <EmptyState
          icon="check_circle"
          title="Talebiniz alındı"
          message={`Talep no: ${ticket}\nYanıtımız ${user.email} adresine gönderilecek. Genellikle 24 saat içinde dönüş yapıyoruz.`}>
          <Button variant="tonal" label="Yardım Merkezine dön" onPress={() => router.back()} />
        </EmptyState>
      </StackScreen>
    );
  }

  return (
    <StackScreen
      title="Destek Talebi"
      backHref="/support"
      footer={
        <Button
          label={busy ? 'Gönderiliyor…' : 'Gönder'}
          icon="send"
          disabled={!valid || busy}
          onPress={send}
          style={styles.grow}
        />
      }>
      <Card style={styles.section}>
        <ThemedText type="titleMd" themeColor="onSurface">
          Konu
        </ThemedText>
        <View style={styles.topics}>
          {TOPICS.map((t) => {
            const selected = t.value === topic;
            return (
              <Pressable
                key={t.value}
                role="radio"
                aria-checked={selected}
                onPress={() => setTopic(t.value)}
                style={[
                  styles.topic,
                  selected
                    ? { backgroundColor: theme.primary, borderColor: theme.primary }
                    : {
                        backgroundColor: theme.surfaceLow,
                        borderColor: `${theme.outlineVariant}66`,
                      },
                ]}>
                <ThemedText type="labelMd" themeColor={selected ? 'surfaceLowest' : 'onSurface'}>
                  {t.label}
                </ThemedText>
              </Pressable>
            );
          })}
        </View>
      </Card>

      <Card style={styles.section}>
        <ThemedText type="titleMd" themeColor="onSurface">
          Mesajınız
        </ThemedText>
        <TextInput
          aria-label="Mesajınız"
          multiline
          value={message}
          onChangeText={setMessage}
          onFocus={() => setFocused(true)}
          onBlur={() => setFocused(false)}
          placeholder="Ne oldu? İstasyon adı, tarih ve saat gibi ayrıntıları ekleyin."
          placeholderTextColor={theme.onSurfaceVariant}
          textAlignVertical="top"
          style={[
            styles.message,
            {
              color: theme.onSurface,
              backgroundColor: theme.surfaceLowest,
              borderColor: focused ? theme.primary : theme.outlineVariant,
            },
          ]}
        />
        <ThemedText type="bodySm" themeColor="onSurfaceVariant">
          {message.trim().length < MIN_LENGTH
            ? `En az ${MIN_LENGTH} karakter (${message.trim().length}/${MIN_LENGTH})`
            : `Yanıt ${user.email} adresine gönderilecek.`}
        </ThemedText>
        {serverError && (
          <ThemedText type="bodySm" themeColor="danger" role="alert">
            {serverError}
          </ThemedText>
        )}
      </Card>
    </StackScreen>
  );
}

const styles = StyleSheet.create({
  grow: {
    flex: 1,
  },
  section: {
    gap: 12,
  },
  topics: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: 8,
  },
  topic: {
    paddingHorizontal: 14,
    paddingVertical: 8,
    borderWidth: 1,
    borderRadius: 12,
  },
  message: {
    minHeight: 140,
    padding: 14,
    borderWidth: 1,
    borderRadius: Radius.lg,
    fontFamily: 'Lato_400Regular',
    fontSize: 15,
    lineHeight: 21,
    outlineWidth: 0,
  },
});
