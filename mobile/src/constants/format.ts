// Written out rather than Intl so the Turkish names are the same on every engine.
const DAYS = ['Paz', 'Pzt', 'Sal', 'Çar', 'Per', 'Cum', 'Cmt'];
const MONTHS = ['Oca', 'Şub', 'Mar', 'Nis', 'May', 'Haz', 'Tem', 'Ağu', 'Eyl', 'Eki', 'Kas', 'Ara'];

const pad = (n: number) => String(n).padStart(2, '0');

/** "Pzt" */
export const formatWeekday = (date: Date) => DAYS[date.getDay()];

/** "24 Ara" */
export const formatDay = (date: Date) => `${date.getDate()} ${MONTHS[date.getMonth()]}`;

/** "18:00" */
export const formatTime = (date: Date) => `${pad(date.getHours())}:${pad(date.getMinutes())}`;

/** "Pzt, 24 Ara · 18:00" */
export const formatDateTime = (ms: number) => {
  const date = new Date(ms);
  return `${formatWeekday(date)}, ${formatDay(date)} · ${formatTime(date)}`;
};

/** Midnight of the day `offset` days from today. */
export function startOfDay(offset = 0) {
  const date = new Date();
  date.setDate(date.getDate() + offset);
  date.setHours(0, 0, 0, 0);
  return date;
}

/** "2026-12-24", the local calendar day, as the API takes dates. */
export const formatIsoDate = (date: Date) =>
  `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;

/** "24 Ara 2026", e.g. for a campaign's last day. */
export const formatLongDay = (ms: number) => {
  const date = new Date(ms);
  return `${formatDay(date)} ${date.getFullYear()}`;
};
