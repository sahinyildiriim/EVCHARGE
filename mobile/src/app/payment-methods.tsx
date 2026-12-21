import { useState } from 'react';
import { Pressable, StyleSheet, View } from 'react-native';

import { ActionSheet } from '@/components/action-sheet';
import { Button } from '@/components/button';
import { Card } from '@/components/card';
import { EmptyState } from '@/components/empty-state';
import { Icon } from '@/components/icon';
import { IconTextField } from '@/components/icon-text-field';
import { StackScreen } from '@/components/stack-screen';
import { ThemedText } from '@/components/themed-text';
import { Brand, Radius } from '@/constants/theme';
import { digitsOf } from '@/constants/validation';
import { useAccount, type PaymentCard } from '@/hooks/use-account';
import { useTheme } from '@/hooks/use-theme';
import { useToast } from '@/hooks/use-toast';
import { errorMessage } from '@/lib/api/client';
import type { AddCardRequest } from '@/lib/api/types';

/** "4242424242424242" → "4242 4242 4242 4242" */
const groupDigits = (value: string) =>
  digitsOf(value)
    .slice(0, 16)
    .replace(/(\d{4})(?=\d)/g, '$1 ');

/**
 * iyzico's sandbox test cards, which the API's fake payment provider mimics too (development
 * only): one that always pays, one declined for insufficient funds.
 */
const TEST_CARDS = [
  { label: 'Test kartı · başarılı', number: '5528790000000008' },
  { label: 'Test kartı · bakiye yetersiz', number: '4111111111111129' },
];
const TEST_CARD_DETAILS = { holder: 'TEST KULLANICI', expiry: '12/30', cvc: '123' };

/** "0829" → "08/29" */
const formatExpiry = (value: string) => {
  const digits = digitsOf(value).slice(0, 4);
  return digits.length > 2 ? `${digits.slice(0, 2)}/${digits.slice(2)}` : digits;
};

const validExpiry = (value: string) => {
  const [month, year] = value.split('/').map(Number);
  if (!month || month > 12 || year === undefined || Number.isNaN(year)) return false;
  const now = new Date();
  const thisYear = now.getFullYear() % 100;
  return year > thisYear || (year === thisYear && month >= now.getMonth() + 1);
};

export default function PaymentMethodsScreen() {
  const { cards, defaultCardId, addCard, removeCard, setDefaultCard, loading } = useAccount();
  const showToast = useToast();
  const fail = (e: unknown) => showToast(errorMessage(e), { tone: 'warning' });
  const [adding, setAdding] = useState(false);
  const [menuFor, setMenuFor] = useState<PaymentCard | null>(null);
  const theme = useTheme();

  return (
    <StackScreen
      title="Ödeme Yöntemlerim"
      backHref="/profile"
      footer={
        !adding && (
          <Button
            label="Yeni kart ekle"
            icon="add"
            onPress={() => setAdding(true)}
            style={styles.grow}
          />
        )
      }>
      {cards.map((card) => (
        <Pressable
          key={card.id}
          role="button"
          aria-label={`${card.brand} sonu ${card.last4}`}
          onPress={() => setMenuFor(card)}
          style={({ pressed }) => pressed && styles.pressed}>
          <CreditCard card={card} isDefault={card.id === defaultCardId} />
        </Pressable>
      ))}

      {cards.length === 0 && !adding && !loading && (
        <EmptyState
          icon="credit_card"
          title="Kayıtlı kartınız yok"
          message="Şarj ücretlerini otomatik ödemek için bir kart ekleyin."
        />
      )}

      {adding && (
        <AddCardForm
          onCancel={() => setAdding(false)}
          onSave={async (card) => {
            await addCard(card);
            setAdding(false);
            showToast('Kartınız eklendi');
          }}
        />
      )}

      <View style={styles.secure}>
        <Icon name="lock" size={16} color={theme.success} />
        <ThemedText type="bodySm" themeColor="onSurfaceVariant" style={styles.grow}>
          Kart bilgileriniz iyzico tarafından güvenle saklanır; uygulamada yalnızca son 4 hane
          tutulur.
        </ThemedText>
      </View>

      <ActionSheet
        visible={menuFor !== null}
        title={menuFor ? `${menuFor.brand} •••• ${menuFor.last4}` : ''}
        message={menuFor ? `Son kullanma ${menuFor.expiry}` : undefined}
        actions={[
          ...(menuFor && menuFor.id !== defaultCardId
            ? [
                {
                  label: 'Varsayılan kart yap',
                  icon: 'star' as const,
                  onPress: () =>
                    setDefaultCard(menuFor.id).then(
                      () => showToast('Varsayılan kart güncellendi'),
                      fail,
                    ),
                },
              ]
            : []),
          {
            label: 'Kartı sil',
            icon: 'delete',
            destructive: true,
            onPress: () => {
              if (!menuFor) return;
              removeCard(menuFor.id).then(
                () => showToast('Kart kaldırıldı', { tone: 'warning' }),
                fail,
              );
            },
          },
        ]}
        onClose={() => setMenuFor(null)}
      />
    </StackScreen>
  );
}

function CreditCard({ card, isDefault }: { card: PaymentCard; isDefault: boolean }) {
  return (
    <View style={styles.creditCard}>
      <View style={styles.cardTop}>
        <ThemedText type="labelLg" style={styles.white}>
          {card.brand}
        </ThemedText>
        {isDefault && (
          <View style={styles.defaultBadge}>
            <Icon name="star" size={12} color={Brand.onBrand} />
            <ThemedText type="labelMd" style={styles.white}>
              Varsayılan
            </ThemedText>
          </View>
        )}
      </View>
      <ThemedText type="titleLg" style={[styles.white, styles.number]}>
        •••• •••• •••• {card.last4}
      </ThemedText>
      <View style={styles.cardTop}>
        <ThemedText type="labelMd" style={styles.white}>
          {card.holder}
        </ThemedText>
        <ThemedText type="monoMd" style={styles.white}>
          {card.expiry}
        </ThemedText>
      </View>
    </View>
  );
}

type AddCardFormProps = {
  onCancel: () => void;
  /** Rejects with the reason when the card is refused, e.g. by iyzico. */
  onSave: (card: AddCardRequest) => Promise<void>;
};

function AddCardForm({ onCancel, onSave }: AddCardFormProps) {
  const [holder, setHolder] = useState('');
  const [number, setNumber] = useState('');
  const [expiry, setExpiry] = useState('');
  const [cvc, setCvc] = useState('');
  const [busy, setBusy] = useState(false);
  const [serverError, setServerError] = useState<string | null>(null);

  const digits = digitsOf(number);
  const valid =
    holder.trim() !== '' && digits.length === 16 && validExpiry(expiry) && cvc.length === 3;

  const save = async () => {
    if (!valid || busy) return;
    const [month, year] = expiry.split('/').map(Number);
    setBusy(true);
    setServerError(null);
    try {
      await onSave({
        holder: holder.trim().toLocaleUpperCase('tr'),
        number: digits,
        expiryMonth: month,
        expiryYear: 2000 + year,
        cvc,
      });
    } catch (error) {
      setServerError(errorMessage(error));
      setBusy(false);
    }
  };

  return (
    <Card style={styles.form}>
      <ThemedText type="titleMd" themeColor="onSurface">
        Yeni kart
      </ThemedText>
      {/* Development builds only: test cards, so trying payments needs no real card. */}
      {__DEV__ &&
        TEST_CARDS.map((card) => (
          <Button
            key={card.number}
            size="sm"
            variant="outline"
            icon="credit_card"
            label={card.label}
            onPress={() => {
              setHolder(TEST_CARD_DETAILS.holder);
              setNumber(groupDigits(card.number));
              setExpiry(TEST_CARD_DETAILS.expiry);
              setCvc(TEST_CARD_DETAILS.cvc);
              setServerError(null);
            }}
          />
        ))}
      <IconTextField
        label="Kart üzerindeki isim"
        icon="person"
        value={holder}
        onChangeText={setHolder}
        autoCapitalize="characters"
        autoComplete="name"
      />
      <IconTextField
        label="Kart numarası"
        icon="credit_card"
        value={number}
        onChangeText={(value) => setNumber(groupDigits(value))}
        keyboardType="number-pad"
        autoComplete="cc-number"
        placeholder="0000 0000 0000 0000"
      />
      <View style={styles.row}>
        <View style={styles.grow}>
          <IconTextField
            label="Son kullanma"
            icon="calendar_month"
            value={expiry}
            onChangeText={(value) => setExpiry(formatExpiry(value))}
            keyboardType="number-pad"
            autoComplete="cc-exp"
            placeholder="AA/YY"
          />
        </View>
        <View style={styles.grow}>
          <IconTextField
            label="CVC"
            icon="lock"
            value={cvc}
            onChangeText={(value) => setCvc(digitsOf(value).slice(0, 3))}
            keyboardType="number-pad"
            autoComplete="cc-csc"
            secureTextEntry
            placeholder="000"
          />
        </View>
      </View>
      {expiry.length === 5 && !validExpiry(expiry) && (
        <ThemedText type="bodySm" themeColor="danger">
          Son kullanma tarihi geçersiz ya da geçmiş.
        </ThemedText>
      )}
      {serverError && (
        <ThemedText type="bodySm" themeColor="danger" role="alert">
          {serverError}
        </ThemedText>
      )}
      <View style={styles.row}>
        <Button variant="outline" label="Vazgeç" onPress={onCancel} style={styles.grow} />
        <Button
          label={busy ? 'Kaydediliyor…' : 'Kaydet'}
          disabled={!valid || busy}
          onPress={save}
          style={styles.grow}
        />
      </View>
    </Card>
  );
}

const styles = StyleSheet.create({
  grow: {
    flex: 1,
  },
  pressed: {
    opacity: 0.85,
  },
  creditCard: {
    gap: 18,
    padding: 20,
    borderRadius: Radius.xl,
    // Payment cards are drawn like the physical card, in the same ink in both modes.
    backgroundColor: Brand.ink,
  },
  cardTop: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
  },
  white: {
    color: Brand.onBrand,
  },
  number: {
    letterSpacing: 1,
  },
  defaultBadge: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 4,
    paddingHorizontal: 10,
    paddingVertical: 2,
    borderRadius: 10,
    backgroundColor: 'rgba(255, 255, 255, 0.2)',
  },
  form: {
    gap: 12,
  },
  row: {
    flexDirection: 'row',
    gap: 10,
  },
  secure: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 8,
  },
});
