import { router } from 'expo-router';
import { useState } from 'react';
import { StyleSheet } from 'react-native';

import { Button } from '@/components/button';
import { IconTextField } from '@/components/icon-text-field';
import { SegmentedControl } from '@/components/segmented-control';
import { StackScreen } from '@/components/stack-screen';
import { ThemedText } from '@/components/themed-text';
import { digitsOf } from '@/constants/validation';
import { useAccount, type Billing } from '@/hooks/use-account';
import { useToast } from '@/hooks/use-toast';
import { errorMessage } from '@/lib/api/client';

const TYPES: { value: Billing['type']; label: string }[] = [
  { value: 'individual', label: 'Bireysel' },
  { value: 'corporate', label: 'Kurumsal' },
];

export default function BillingScreen() {
  const { billing, updateBilling } = useAccount();
  const showToast = useToast();
  const [draft, setDraft] = useState<Billing>(
    billing ?? { type: 'individual', name: '', idNumber: '', taxOffice: '', address: '' },
  );
  const [busy, setBusy] = useState(false);
  const [serverError, setServerError] = useState<string | null>(null);
  const corporate = draft.type === 'corporate';

  // T.C. kimlik no has 11 digits, vergi no 10.
  const idLength = corporate ? 10 : 11;
  const valid =
    draft.name.trim() !== '' &&
    draft.idNumber.length === idLength &&
    draft.address.trim().length >= 10 &&
    (!corporate || draft.taxOffice.trim() !== '');

  const save = async () => {
    if (!valid || busy) return;
    setBusy(true);
    setServerError(null);
    try {
      await updateBilling(draft);
      showToast('Fatura bilgileriniz kaydedildi');
      router.back();
    } catch (e) {
      setServerError(errorMessage(e));
      setBusy(false);
    }
  };

  return (
    <StackScreen
      title="Fatura Bilgilerim"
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
      <ThemedText type="bodyMd" themeColor="onSurfaceVariant">
        Şarj faturalarınız bu bilgilerle düzenlenir ve e-posta adresinize gönderilir.
      </ThemedText>

      <SegmentedControl
        role="radio"
        options={TYPES}
        value={draft.type}
        onChange={(type) => setDraft({ ...draft, type, idNumber: '' })}
      />

      <IconTextField
        label={corporate ? 'Şirket unvanı' : 'Ad soyad'}
        icon={corporate ? 'business' : 'person'}
        value={draft.name}
        onChangeText={(name) => setDraft({ ...draft, name })}
      />
      <IconTextField
        label={corporate ? 'Vergi numarası' : 'T.C. kimlik numarası'}
        icon="badge"
        value={draft.idNumber}
        onChangeText={(value) =>
          setDraft({ ...draft, idNumber: digitsOf(value).slice(0, idLength) })
        }
        keyboardType="number-pad"
        placeholder={`${idLength} haneli`}
      />
      {corporate && (
        <IconTextField
          label="Vergi dairesi"
          icon="business"
          value={draft.taxOffice}
          onChangeText={(taxOffice) => setDraft({ ...draft, taxOffice })}
        />
      )}
      <IconTextField
        label="Fatura adresi"
        icon="home"
        value={draft.address}
        onChangeText={(address) => setDraft({ ...draft, address })}
        autoComplete="street-address"
        hint="Mahalle, cadde, no, ilçe / il"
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
});
