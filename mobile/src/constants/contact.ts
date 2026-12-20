// TODO: replace these placeholders with the company's real contact details before release.
export const CONTACT = {
  phone: '0850 000 00 00',
  email: 'destek@evcharge.com.tr',
  address: 'Maslak Mah. Büyükdere Cad. No: 1, Sarıyer / İstanbul',
  hours: 'Çağrı merkezi 7/24 · Ofis hafta içi 09:00 – 18:00',
};

/** "0850 000 00 00" → "tel:08500000000" */
export const telUrl = (phone: string) => `tel:${phone.replace(/\s/g, '')}`;
