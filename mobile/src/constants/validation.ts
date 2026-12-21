/** Loose check, enough to catch typos; the backend will verify the address. */
export const isEmail = (value: string) => /^\S+@\S+\.\S+$/.test(value.trim());

/** Only the digits of a value, e.g. a card number typed with spaces. */
export const digitsOf = (value: string) => value.replace(/\D/g, '');

/** Turkish phone numbers have 10 digits after +90 (PhoneNumbers on the server). */
export const PHONE_DIGITS = 10;

/** The digits after +90, whether typed with +90, a leading 0 or neither; at most 10. */
export function nationalDigits(value: string) {
  let digits = digitsOf(value);
  if (digits.startsWith('90')) digits = digits.slice(2);
  else if (digits.startsWith('0')) digits = digits.slice(1);
  return digits.slice(0, PHONE_DIGITS);
}

/**
 * Formats a phone number as it is typed, "+90 555 123 45 67", and stops at 10 digits.
 * Empty stays empty, so the field can be cleared.
 */
export function formatPhone(value: string) {
  const digits = nationalDigits(value);
  if (digits === '') return '';
  const groups = [digits.slice(0, 3), digits.slice(3, 6), digits.slice(6, 8), digits.slice(8)];
  return `+90 ${groups.filter(Boolean).join(' ')}`;
}

/** Empty (the phone is optional) or a full 10-digit number. */
export const isPhone = (value: string) =>
  value.trim() === '' || nationalDigits(value).length === PHONE_DIGITS;
