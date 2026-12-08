export interface Profile {
  name: string;
  birthDate: string | null;
  interests: string[];
  timeZone: string;
  today: string;
  age: number | null;
  zodiac: string | null;
}
export interface Topic {
  id: string;
  label: string;
}
export interface Habit {
  id: string;
  name: string;
  startDate: string;
  completed: boolean;
  history: string[];
}
export interface Tarot {
  name: string;
  symbol: string;
  meaning: string;
}
export interface Roll {
  id: string;
  value: number;
  createdAt: string;
}
export interface Day {
  date: string;
  affirmation: string;
  tarot: Tarot | null;
  rolls: Roll[];
  hasBirthday: boolean;
}
export interface Article {
  id: string;
  title: string;
  summary: string;
  url: string;
  sourceId: string;
  publishedAt: string;
  fetchedAt: string;
  dateEstimated: boolean;
  topics: string[];
  vote: number;
  score: {
    total: number;
    interests: number;
    learning: number;
    freshness: number;
    reaction: number;
    matchedInterests: string[];
  };
}
export interface News {
  items: Article[];
  sources: {
    id: string;
    name: string;
    url: string;
    lastSuccessAt: string | null;
    lastAttemptAt: string | null;
    error: string | null;
  }[];
  weights: Record<string, number>;
  reactionCount: number;
  interests: string[];
  adaptationResetAt: string | null;
  updatedAt: string;
  refreshing: boolean;
  candidateCount: number;
}
export async function api<T>(url: string, method = 'GET', body?: unknown): Promise<T> {
  const response = await fetch(`/api${url}`, {
    method,
    credentials: 'same-origin',
    headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  if (!response.ok) {
    const problem = await response.json().catch(() => ({}));
    const errors = problem.errors ? Object.values(problem.errors).flat().join(' ') : null;
    throw new Error(
      errors || problem.detail || `Запрос не выполнен (${response.status}). Повторите попытку.`,
    );
  }
  return response.status === 204 ? (undefined as T) : response.json();
}
export const labels: Record<string, string> = {
  technology: 'Технологии',
  ai: 'Искусственный интеллект',
  science: 'Наука',
  culture: 'Культура',
  health: 'Здоровье',
  business: 'Бизнес',
  world: 'Мир',
};
export function dateLabel(
  date: string,
  options: Intl.DateTimeFormatOptions = { day: 'numeric', month: 'long' },
) {
  return new Date(`${date}T12:00:00`).toLocaleDateString('ru-RU', options);
}
export function addDays(date: string, amount: number) {
  const d = new Date(`${date}T12:00:00Z`);
  d.setUTCDate(d.getUTCDate() + amount);
  return d.toISOString().slice(0, 10);
}
export function timeAgo(value: string) {
  const minutes = Math.max(0, Math.floor((Date.now() - new Date(value).getTime()) / 60000));
  return minutes < 1
    ? 'только что'
    : minutes < 60
      ? `${minutes} мин назад`
      : minutes < 1440
        ? `${Math.floor(minutes / 60)} ч назад`
        : `${Math.floor(minutes / 1440)} дн назад`;
}
