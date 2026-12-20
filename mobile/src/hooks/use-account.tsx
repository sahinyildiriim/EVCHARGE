import { createContext, use, type ReactNode } from 'react';

import { useAuth } from '@/hooks/use-auth';
import { useResource } from '@/hooks/use-resource';
import { del, get, patch, post, put } from '@/lib/api/client';
import type {
  AddCardRequest,
  BillingProfileDto,
  CardBrand,
  PaymentCardDto,
  RfidCardDto,
  UserSettings,
} from '@/lib/api/types';

export type PaymentCard = {
  id: number;
  holder: string;
  /** Last four digits only; the full number is kept by iyzico, never by the app. */
  last4: string;
  /** "08/29" */
  expiry: string;
  brand: string;
  isDefault: boolean;
};

export type RfidCard = { id: number; label: string; number: string; active: boolean };

export type Billing = {
  type: 'individual' | 'corporate';
  name: string;
  /** T.C. kimlik no for individuals, vergi no for companies. */
  idNumber: string;
  taxOffice: string;
  address: string;
};

export type Settings = UserSettings;

const BRAND_LABELS: Record<CardBrand, string> = {
  visa: 'Visa',
  mastercard: 'Mastercard',
  troy: 'Troy',
  amex: 'Amex',
};

const toCard = (card: PaymentCardDto): PaymentCard => ({
  id: card.id,
  holder: card.holder,
  last4: card.last4,
  expiry: `${String(card.expiryMonth).padStart(2, '0')}/${String(card.expiryYear % 100).padStart(2, '0')}`,
  brand: BRAND_LABELS[card.brand] ?? card.brand,
  isDefault: card.isDefault,
});

const toRfid = (card: RfidCardDto): RfidCard => ({
  id: card.id,
  label: card.name,
  number: card.uid,
  active: card.isActive,
});

const toBilling = (profile: BillingProfileDto): Billing => ({
  type: profile.type,
  name: profile.name,
  idNumber: profile.taxId,
  taxOffice: profile.taxOffice ?? '',
  address: profile.address,
});

const DEFAULT_SETTINGS: Settings = {
  pushNotifications: true,
  campaignEmails: false,
  smsNotifications: true,
  useLocation: true,
};

type AccountContextValue = {
  loading: boolean;
  cards: PaymentCard[];
  defaultCardId: number | null;
  addCard: (card: AddCardRequest) => Promise<void>;
  removeCard: (id: number) => Promise<void>;
  setDefaultCard: (id: number) => Promise<void>;
  rfidCards: RfidCard[];
  addRfidCard: (card: { label: string; number: string }) => Promise<void>;
  toggleRfidCard: (id: number) => Promise<void>;
  removeRfidCard: (id: number) => Promise<void>;
  /** Null until the driver saves billing details. */
  billing: Billing | null;
  updateBilling: (billing: Billing) => Promise<void>;
  settings: Settings;
  updateSettings: (settings: Partial<Settings>) => Promise<void>;
  reload: () => Promise<void>;
};

const AccountContext = createContext<AccountContextValue | null>(null);

/** The signed-in driver's cards, RFID cards, billing details and settings. */
export function AccountProvider({ children }: { children: ReactNode }) {
  const { user } = useAuth();
  const userId = user?.id ?? null;
  const resource = useResource(userId, async () => {
    const [cardList, rfidList, billingProfile, userSettings] = await Promise.all([
      get<PaymentCardDto[]>('/api/payment-cards'),
      get<RfidCardDto[]>('/api/rfid-cards'),
      // 204 (nothing saved yet) arrives as undefined.
      get<BillingProfileDto | undefined>('/api/me/billing'),
      get<UserSettings>('/api/me/settings'),
    ]);
    return {
      cards: cardList.map(toCard),
      rfidCards: rfidList.map(toRfid),
      billing: billingProfile ? toBilling(billingProfile) : null,
      settings: userSettings,
    };
  });
  const { loading, mutate } = resource;
  const cards = resource.data?.cards ?? [];
  const rfidCards = resource.data?.rfidCards ?? [];
  const billing = resource.data?.billing ?? null;
  const settings = resource.data?.settings ?? DEFAULT_SETTINGS;

  const setCards = (update: (cards: PaymentCard[]) => PaymentCard[]) =>
    mutate((data) => ({ ...data, cards: update(data.cards) }));
  const setRfidCards = (update: (cards: RfidCard[]) => RfidCard[]) =>
    mutate((data) => ({ ...data, rfidCards: update(data.rfidCards) }));
  const setSettings = (next: Settings) => mutate((data) => ({ ...data, settings: next }));

  const loadCards = async () => {
    const list = (await get<PaymentCardDto[]>('/api/payment-cards')).map(toCard);
    setCards(() => list);
  };

  const value: AccountContextValue = {
    loading,
    cards,
    defaultCardId: cards.find((card) => card.isDefault)?.id ?? null,
    addCard: async (card) => {
      await post<PaymentCardDto>('/api/payment-cards', card);
      await loadCards();
    },
    removeCard: async (id) => {
      await del(`/api/payment-cards/${id}`);
      // Removing the default card makes another one the default on the server.
      await loadCards();
    },
    setDefaultCard: async (id) => {
      await post(`/api/payment-cards/${id}/default`);
      setCards((current) => current.map((card) => ({ ...card, isDefault: card.id === id })));
    },
    rfidCards,
    addRfidCard: async ({ label, number }) => {
      const card = await post<RfidCardDto>('/api/rfid-cards', { name: label, uid: number });
      setRfidCards((current) => [...current, toRfid(card)]);
    },
    toggleRfidCard: async (id) => {
      const card = rfidCards.find((c) => c.id === id);
      if (!card) return;
      const updated = await patch<RfidCardDto>(`/api/rfid-cards/${id}`, { isActive: !card.active });
      setRfidCards((current) => current.map((c) => (c.id === id ? toRfid(updated) : c)));
    },
    removeRfidCard: async (id) => {
      await del(`/api/rfid-cards/${id}`);
      setRfidCards((current) => current.filter((c) => c.id !== id));
    },
    billing,
    updateBilling: async (draft) => {
      const saved = await put<BillingProfileDto>('/api/me/billing', {
        type: draft.type,
        name: draft.name.trim(),
        taxId: draft.idNumber,
        taxOffice: draft.type === 'corporate' ? draft.taxOffice.trim() : null,
        address: draft.address.trim(),
      });
      mutate((data) => ({ ...data, billing: toBilling(saved) }));
    },
    settings,
    updateSettings: async (changes) => {
      // Switches flip at once; a failed save puts them back.
      const previous = settings;
      setSettings({ ...settings, ...changes });
      try {
        setSettings(await patch<UserSettings>('/api/me/settings', changes));
      } catch (error) {
        setSettings(previous);
        throw error;
      }
    },
    reload: resource.reload,
  };

  return <AccountContext value={value}>{children}</AccountContext>;
}

export function useAccount() {
  const context = use(AccountContext);
  if (!context) throw new Error('useAccount must be used inside AccountProvider');
  return context;
}
