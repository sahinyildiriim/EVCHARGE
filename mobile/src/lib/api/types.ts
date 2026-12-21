/**
 * Shapes the EVCharge API sends and accepts. Enums arrive as camelCase strings, times as ISO
 * strings with an offset, money and kWh as plain numbers.
 */

export type ConnectorType = 'type2' | 'ccs2' | 'chademo';
export type CurrentType = 'ac' | 'dc';
export type ConnectorStatus = 'available' | 'outOfService';
export type StationAvailability = 'available' | 'busy' | 'offline';
export type StationUsage = 'public' | 'restricted';

export type UserProfile = {
  id: string;
  fullName: string;
  email: string;
  phone: string | null;
  roles: string[];
  operatorId: number | null;
};

export type AuthResponse = {
  accessToken: string;
  accessTokenExpiresAt: string;
  refreshToken: string;
  refreshTokenExpiresAt: string;
  user: UserProfile;
};

export type UserSettings = {
  pushNotifications: boolean;
  campaignEmails: boolean;
  smsNotifications: boolean;
  useLocation: boolean;
};

export type Page<T> = { items: T[]; total: number; pageNumber: number; pageSize: number };

export type StationSummaryDto = {
  id: number;
  name: string;
  address: string;
  latitude: number;
  longitude: number;
  distanceKm: number | null;
  maxPowerKw: number;
  connectorTypes: ConnectorType[];
  minPricePerKwh: number | null;
  availability: StationAvailability;
  usage: StationUsage;
  isGreen: boolean;
  isFavorite: boolean;
  networkName: string | null;
};

export type ConnectorDto = {
  id: number;
  type: ConnectorType;
  current: CurrentType;
  powerKw: number;
  pricePerKwh: number;
  status: ConnectorStatus;
  inUse: boolean;
};

export type StationDetailDto = {
  id: number;
  name: string;
  address: string;
  city: string | null;
  latitude: number;
  longitude: number;
  distanceKm: number | null;
  availability: StationAvailability;
  usage: StationUsage;
  isGreen: boolean;
  isFavorite: boolean;
  networkName: string | null;
  connectors: ConnectorDto[];
  attribution: { provider: string; license: string | null } | null;
};

export type BusyInterval = { from: string; to: string; reason: 'appointment' | 'chargingSession' };

export type ConnectorSchedule = {
  connectorId: number;
  type: ConnectorType;
  powerKw: number;
  status: ConnectorStatus;
  busy: BusyInterval[];
};

export type StationSchedule = {
  stationId: number;
  date: string;
  timeZone: string;
  connectors: ConnectorSchedule[];
};

export type VehicleDto = {
  id: number;
  name: string;
  batteryKwh: number;
  connectorTypes: ConnectorType[];
  maxAcKw: number | null;
  maxDcKw: number | null;
  isDefault: boolean;
};

export type SaveVehicleRequest = {
  name: string;
  batteryKwh: number;
  connectorTypes: ConnectorType[];
  maxAcKw: number | null;
  maxDcKw: number | null;
};

export type AppointmentStatus = 'confirmed' | 'fulfilled' | 'cancelled' | 'noShow';

export type AppointmentDto = {
  id: number;
  stationId: number;
  stationName: string;
  stationAddress: string;
  connectorId: number;
  connectorType: ConnectorType;
  connectorPowerKw: number;
  vehicleId: number | null;
  vehicleName: string;
  startsAt: string;
  endsAt: string;
  status: AppointmentStatus;
  reservationFee: number;
  refundableIfCancelled: boolean;
  createdAt: string;
  cancelledAt: string | null;
};

export type CreateAppointmentRequest = {
  connectorId: number;
  vehicleId: number;
  startsAt: string;
  durationMinutes: number;
  cardId?: number;
};

export type CancelAppointmentResult = { appointment: AppointmentDto; refunded: boolean };

export type CardBrand = 'visa' | 'mastercard' | 'troy' | 'amex';

export type PaymentCardDto = {
  id: number;
  holder: string;
  brand: CardBrand;
  last4: string;
  expiryMonth: number;
  expiryYear: number;
  isDefault: boolean;
};

export type AddCardRequest = {
  holder: string;
  number: string;
  expiryMonth: number;
  expiryYear: number;
  cvc: string;
};

export type CampaignStatus = 'notAdded' | 'added' | 'used';

export type CampaignDto = {
  id: number;
  code: string;
  title: string;
  description: string;
  discountPercent: number;
  maxDiscountAmount: number;
  greenStationsOnly: boolean;
  current: CurrentType | null;
  startsAt: string | null;
  endsAt: string | null;
  status: CampaignStatus;
  usedAt: string | null;
  discountAmount: number | null;
  sessionId: number | null;
};

export type RfidCardDto = { id: number; name: string; uid: string; isActive: boolean; createdAt: string };

export type SupportTopic = 'charging' | 'payment' | 'appointment' | 'account' | 'other';

export type SupportRequestDto = {
  id: number;
  reference: string;
  topic: SupportTopic;
  message: string;
  status: string;
  createdAt: string;
};

export type BillingType = 'individual' | 'corporate';

export type BillingProfileDto = {
  type: BillingType;
  name: string;
  taxId: string;
  taxOffice: string | null;
  address: string;
  updatedAt: string;
};

export type SaveBillingProfileRequest = Omit<BillingProfileDto, 'updatedAt'>;

export type MonthlyStatistics = {
  year: number;
  month: number;
  energyKwh: number;
  amount: number;
  sessionCount: number;
  averagePricePerKwh: number | null;
};

export type ChargingStatistics = {
  months: MonthlyStatistics[];
  totalEnergyKwh: number;
  totalAmount: number;
  totalSessions: number;
  averagePricePerKwh: number | null;
  totalDiscount: number;
};

export type SessionStatus = 'active' | 'completed';
/** `awaitingPayment`: stopped, waiting for the driver to pay with a card of their choice. */
export type SessionPaymentStatus = 'pending' | 'paid' | 'failed' | 'awaitingPayment';

export type SessionDto = {
  id: number;
  stationId: number;
  stationName: string;
  connectorId: number;
  connectorType: ConnectorType;
  appointmentId: number | null;
  vehicleName: string;
  powerKw: number;
  pricePerKwh: number;
  startedAt: string;
  endedAt: string | null;
  status: SessionStatus;
  /** So far while active, in total once completed. */
  energyKwh: number;
  /** So far while active; what was charged (after any discount) once completed. */
  amount: number;
  discountAmount: number;
  campaignCode: string | null;
  paymentStatus: SessionPaymentStatus;
  /** Held on the card at the start: the most the session can cost. */
  holdAmount: number;
  estimatedFullAt: string | null;
};

export type StartSessionRequest = { connectorId: number; vehicleId: number; cardId?: number };
