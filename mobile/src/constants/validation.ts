/** Loose check, enough to catch typos; the backend will verify the address. */
export const isEmail = (value: string) => /^\S+@\S+\.\S+$/.test(value.trim());

/** Only the digits of a value, e.g. a card number typed with spaces. */
export const digitsOf = (value: string) => value.replace(/\D/g, '');
