import { useState } from 'react';
import { Pressable, StyleSheet, View } from 'react-native';

import { ActionSheet } from '@/components/action-sheet';
import { Button } from '@/components/button';
import { Card } from '@/components/card';
import { EmptyState } from '@/components/empty-state';
import { Icon } from '@/components/icon';
import { IconTextField } from '@/components/icon-text-field';
import { IconTile } from '@/components/icon-tile';
import { ThemedSwitch } from '@/components/list-row';
import { StackScreen } from '@/components/stack-screen';
import { ThemedText } from '@/components/themed-text';
import { useAccount, type RfidCard } from '@/hooks/use-account';
import { useTheme } from '@/hooks/use-theme';
import { useToast } from '@/hooks/use-toast';
import { errorMessage } from '@/lib/api/client';

/** RFID UIDs are hex; shown in pairs so they are easy to compare with the card. */
const formatUid = (value: string) =>
  value
    .toUpperCase()
    .replace(/[^0-9A-F]/g, '')
    .slice(0, 14)
    .replace(/(.{2})(?=.)/g, '$1 ');

export default function RfidCardsScreen() {
  const theme = useTheme();
  const { rfidCards, addRfidCard, toggleRfidCard, removeRfidCard } = useAccount();
  const showToast = useToast();
  const [adding, setAdding] = useState(false);
  const [label, setLabel] = useState('');
  const [uid, setUid] = useState('');
  const [deleting, setDeleting] = useState<RfidCard | null>(null);
  const [busy, setBusy] = useState(false);
  const [serverError, setServerError] = useState<string | null>(null);
  const fail = (e: unknown) => showToast(errorMessage(e), { tone: 'warning' });

  const uidDigits = uid.replace(/ /g, '');
  const valid = label.trim() !== '' && uidDigits.length >= 8;

  const save = async () => {
    if (!valid || busy) return;
    setBusy(true);
    setServerError(null);
    try {
      await addRfidCard({ label: label.trim(), number: uid });
      showToast('RFID kartınız eklendi');
      setLabel('');
      setUid('');
      setAdding(false);
    } catch (e) {
      setServerError(errorMessage(e));
    } finally {
      setBusy(false);
    }
  };

  return (
    <StackScreen
      title="RFID Kartlarım"
      backHref="/profile"
      footer={
        !adding && (
          <Button
            label="Kart tanımla"
            icon="add"
            onPress={() => setAdding(true)}
            style={styles.grow}
          />
        )
      }>
      <Card style={[styles.info, { backgroundColor: theme.surfaceLow }]}>
        <Icon name="nfc" size={22} color={theme.primary} />
        <ThemedText type="bodySm" themeColor="onSurfaceVariant" style={styles.grow}>
          RFID kartınızı şarj ünitesindeki okuyucuya yaklaştırarak uygulamayı açmadan şarj
          başlatabilirsiniz. Kaybolan kartı pasif yaparak kullanımını durdurun.
        </ThemedText>
      </Card>

      {rfidCards.map((card) => (
        <Card key={card.id} style={styles.card}>
          <IconTile
            icon="credit_card"
            size={44}
            iconSize={20}
            themeColor={card.active ? 'primary' : 'onSurfaceVariant'}
          />
          <View style={styles.grow}>
            <ThemedText type="titleMd" themeColor="onSurface">
              {card.label}
            </ThemedText>
            <ThemedText type="monoMd" themeColor="onSurfaceVariant">
              {card.number}
            </ThemedText>
            <ThemedText type="labelMd" themeColor={card.active ? 'success' : 'onSurfaceVariant'}>
              {card.active ? 'Aktif' : 'Pasif'}
            </ThemedText>
          </View>
          <ThemedSwitch
            aria-label={`${card.label} aktif`}
            value={card.active}
            onValueChange={() => toggleRfidCard(card.id).catch(fail)}
          />
          <Pressable
            role="button"
            aria-label={`${card.label} sil`}
            onPress={() => setDeleting(card)}
            hitSlop={8}>
            <Icon name="delete" size={20} color={theme.onSurfaceVariant} />
          </Pressable>
        </Card>
      ))}

      {rfidCards.length === 0 && !adding && (
        <EmptyState
          icon="nfc"
          title="Tanımlı kartınız yok"
          message="Kartın arkasındaki numarayı girerek hesabınıza bağlayın."
        />
      )}

      {adding && (
        <Card style={styles.form}>
          <ThemedText type="titleMd" themeColor="onSurface">
            Yeni RFID kart
          </ThemedText>
          <IconTextField
            label="Kart adı"
            icon="edit"
            value={label}
            onChangeText={setLabel}
            placeholder="Örn. İş arabası"
          />
          <IconTextField
            label="Kart numarası (UID)"
            icon="nfc"
            value={uid}
            onChangeText={(value) => setUid(formatUid(value))}
            autoCapitalize="characters"
            autoCorrect={false}
            placeholder="04 A2 1B 9C"
          />
          {serverError && (
            <ThemedText type="bodySm" themeColor="danger" role="alert">
              {serverError}
            </ThemedText>
          )}
          <View style={styles.row}>
            <Button
              variant="outline"
              label="Vazgeç"
              onPress={() => setAdding(false)}
              style={styles.grow}
            />
            <Button
              label={busy ? 'Kaydediliyor…' : 'Kaydet'}
              disabled={!valid || busy}
              onPress={save}
              style={styles.grow}
            />
          </View>
        </Card>
      )}

      <ActionSheet
        visible={deleting !== null}
        title="Kart silinsin mi?"
        message={`${deleting?.label ?? ''} hesabınızdan kaldırılır ve şarj başlatamaz.`}
        actions={[
          {
            label: 'Kartı sil',
            icon: 'delete',
            destructive: true,
            onPress: () => {
              if (!deleting) return;
              removeRfidCard(deleting.id).then(
                () => showToast('RFID kartı silindi', { tone: 'warning' }),
                fail,
              );
            },
          },
        ]}
        onClose={() => setDeleting(null)}
      />
    </StackScreen>
  );
}

const styles = StyleSheet.create({
  grow: {
    flex: 1,
  },
  info: {
    flexDirection: 'row',
    alignItems: 'flex-start',
    gap: 12,
  },
  card: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 12,
  },
  form: {
    gap: 12,
  },
  row: {
    flexDirection: 'row',
    gap: 10,
  },
});
