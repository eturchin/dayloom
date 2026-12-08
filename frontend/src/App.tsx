import { useEffect, useState } from 'react';
import { ActionIcon, Alert, Button, Skeleton, Tooltip } from '@mantine/core';
import { DatePicker } from '@mantine/dates';
import { useQuery } from '@tanstack/react-query';
import {
  ArrowLeft,
  ArrowRight,
  CalendarDays,
  CheckCheck,
  CircleHelp,
  CodeXml,
  LayoutDashboard,
  MoonStar,
  Newspaper,
  Settings2,
  Sun,
  UserRound,
} from 'lucide-react';
import { addDays, api, dateLabel } from './api';
import type { Day, Profile } from './api';
import ProfileModal from './ProfileModal';
import HabitsPanel from './HabitsPanel';
import NewsPanel from './NewsPanel';
import RitualsPanel from './RitualsPanel';

function storedDate() {
  try {
    const value = localStorage.getItem('dayloom.selectedDate');
    return value &&
      /^\d{4}-\d{2}-\d{2}$/.test(value) &&
      value >= '1900-01-01' &&
      value <= '2200-12-31' &&
      new Date(`${value}T12:00:00Z`).toISOString().slice(0, 10) === value
      ? value
      : '';
  } catch {
    return '';
  }
}
export default function App() {
  const profile = useQuery({
    queryKey: ['profile'],
    queryFn: () => api<Profile>('/profile'),
    refetchInterval: 60000,
  });
  const [date, setDate] = useState(storedDate);
  const [calendarMonth, setCalendarMonth] = useState<string | undefined>(date || undefined);
  const [profileOpen, setProfileOpen] = useState(false);
  const [active, setActive] = useState('dashboard');
  useEffect(() => {
    if (!date && profile.data) setDate(profile.data.today);
  }, [profile.data, date]);
  useEffect(() => {
    if (date) setCalendarMonth(date);
  }, [date]);
  useEffect(() => {
    if (date)
      try {
        localStorage.setItem('dayloom.selectedDate', date);
      } catch {
        /* Server data remains available if browser storage is disabled. */
      }
  }, [date]);
  const day = useQuery({
    queryKey: ['day', date],
    queryFn: () => api<Day>(`/days/${date}`),
    enabled: !!profile.data && !!date,
  });
  const nav = [
    { id: 'dashboard', label: 'Мой день', Icon: LayoutDashboard },
    { id: 'habits', label: 'Привычки', Icon: CheckCheck },
    { id: 'news', label: 'Новости', Icon: Newspaper },
    { id: 'rituals', label: 'Развлечения', Icon: MoonStar },
  ];
  return (
    <div className="app-shell">
      <a className="skip-link" href="#content">
        Перейти к содержимому
      </a>
      <aside className="sidebar">
        <a href="#dashboard" className="brand" aria-label="Dayloom, мой день">
          <span className="brand-mark">
            d<span />
          </span>
          <span>
            dayloom<i>пространство вашего дня</i>
          </span>
        </a>
        <div className="sidebar-section">Ваше пространство</div>
        <nav aria-label="Основная навигация">
          {nav.map(({ id, label, Icon }) => (
            <a
              key={id}
              href={`#${id}`}
              onClick={() => setActive(id)}
              className={active === id ? 'active' : ''}
            >
              <Icon size={20} />
              {label}
              {active === id && <span className="nav-dot" />}
            </a>
          ))}
        </nav>
        <div className="sidebar-bottom">
          <div className="personal-note">
            <Sun size={25} />
            <p>
              Не идеальный день.
              <br />
              Просто ваш.
            </p>
            <span>Немного внимания к себе каждый день.</span>
          </div>
          <a
            href="https://github.com/eturchin/dayloom"
            target="_blank"
            rel="noreferrer"
            className="source-link"
          >
            <CodeXml size={17} />
            Как устроен Dayloom
            <ArrowRight size={15} />
          </a>
          <span className="demo-label">Демоверсия · общий профиль</span>
        </div>
      </aside>
      <main id="content">
        <header className="topbar">
          <div>
            <span className="topbar-title">Мой день</span>
            <span className="topbar-subtitle">Планы, привычки и немного вдохновения</span>
          </div>
          <button
            className="profile-button"
            onClick={() => setProfileOpen(true)}
            disabled={!profile.data}
          >
            <span className="avatar">
              {profile.data?.name.slice(0, 1).toUpperCase() || <UserRound size={18} />}
            </span>
            <span>
              {profile.data?.name || 'Загружаем профиль'}
              <small>
                {profile.data?.zodiac
                  ? `${profile.data.age} лет · ${profile.data.zodiac}`
                  : 'Настроить профиль'}
              </small>
            </span>
            <Settings2 size={17} />
          </button>
        </header>
        {profile.isPending ? (
          <div className="page-content">
            <Skeleton height={120} mb={24} />
            <Skeleton height={400} />
          </div>
        ) : profile.error ? (
          <div className="page-content">
            <Alert color="red" title="Не удалось открыть кабинет">
              <p>{profile.error.message}</p>
              <Button onClick={() => profile.refetch()}>Повторить</Button>
            </Alert>
          </div>
        ) : profile.data && date ? (
          <div className="page-content" id="dashboard">
            <div className="day-header">
              <div>
                <p className="greeting">
                  {profile.data.name === 'Гость'
                    ? 'Рады вас видеть'
                    : `Здравствуйте, ${profile.data.name}`}{' '}
                  <Sun size={18} />
                </p>
                <h1>Пусть день сложится.</h1>
                <p className="day-subtitle">Соберите его из того, что важно именно вам.</p>
              </div>
              <div className="day-navigation">
                <span>
                  {date === profile.data.today ? 'Сегодня' : dateLabel(date, { weekday: 'long' })}
                </span>
                <div>
                  <Tooltip label="Предыдущий день">
                    <ActionIcon
                      variant="subtle"
                      aria-label="Предыдущий день"
                      disabled={date <= '1900-01-01'}
                      onClick={() => setDate(addDays(date, -1))}
                    >
                      <ArrowLeft size={17} />
                    </ActionIcon>
                  </Tooltip>
                  <strong>
                    {dateLabel(date, { day: 'numeric', month: 'long', year: 'numeric' })}
                  </strong>
                  <Tooltip label="Следующий день">
                    <ActionIcon
                      variant="subtle"
                      aria-label="Следующий день"
                      disabled={date >= '2200-12-31'}
                      onClick={() => setDate(addDays(date, 1))}
                    >
                      <ArrowRight size={17} />
                    </ActionIcon>
                  </Tooltip>
                </div>
                {date !== profile.data.today && (
                  <button
                    className="text-button"
                    onClick={() => {
                      setDate(profile.data!.today);
                      setCalendarMonth(profile.data!.today);
                    }}
                  >
                    Вернуться к сегодня
                  </button>
                )}
              </div>
            </div>
            {!profile.data.birthDate && (
              <div className="onboarding">
                <span>
                  <UserRound size={16} />
                  Добавьте дату рождения и выберите свои интересы.
                </span>
                <button className="text-button" onClick={() => setProfileOpen(true)}>
                  Настроить профиль <ArrowRight size={14} />
                </button>
              </div>
            )}
            <div className="dashboard-grid">
              <section className="tile calendar-tile" aria-labelledby="calendar-title">
                <div className="section-heading">
                  <div className="heading-with-icon">
                    <CalendarDays size={20} />
                    <h2 id="calendar-title">Календарь</h2>
                  </div>
                  <button className="text-button" onClick={() => setDate(profile.data!.today)}>
                    Сегодня
                  </button>
                </div>
                <DatePicker
                  aria-label="Выбрать день"
                  nextLabel="Следующий месяц"
                  previousLabel="Предыдущий месяц"
                  value={date}
                  date={calendarMonth}
                  onDateChange={setCalendarMonth}
                  onChange={(d) => d && setDate(d)}
                  minDate="1900-01-01"
                  maxDate="2200-12-31"
                  size="md"
                  allowDeselect={false}
                />
                <p className="calendar-note">
                  <span className="status-dot" />
                  Выбранный день управляет привычками и развлечениями.
                </p>
              </section>
              <HabitsPanel date={date} selectDate={setDate} />
              <section className="affirmation" aria-label="Установка дня">
                <div className="affirmation-top">
                  <span>
                    <Sun size={18} />
                    Установка дня
                  </span>
                  <span className="entertainment-tag">Развлечение</span>
                </div>
                <div className="sun-drawing" aria-hidden="true">
                  <div />
                  <span />
                  <i />
                </div>
                {day.isPending ? (
                  <Skeleton height={110} />
                ) : (
                  <blockquote>
                    {day.data?.affirmation || 'Оставьте немного места для себя.'}
                  </blockquote>
                )}
                <p>
                  Небольшое напоминание, а не обещание.
                  <br />
                  Для {dateLabel(date)}.
                </p>
                <span className="affirmation-bottom">Меньше спешки. Больше своего.</span>
              </section>
              <div className="news-column">
                <NewsPanel profile={profile.data} editProfile={() => setProfileOpen(true)} />
              </div>
              <div className="rituals-column">
                {day.data ? (
                  <RitualsPanel
                    key={`${date}-${profile.data.birthDate}`}
                    day={day.data}
                    date={date}
                    profile={profile.data}
                    editProfile={() => setProfileOpen(true)}
                  />
                ) : day.error ? (
                  <Alert color="red" title="День не загрузился">
                    <p>{day.error.message}</p>
                    <Button onClick={() => day.refetch()}>Повторить</Button>
                  </Alert>
                ) : (
                  <Skeleton height={550} />
                )}
                <div className="storage-note">
                  <CircleHelp size={18} />
                  <p>
                    Всё важное сохраняется на сервере: профиль, отметки, карта, броски и реакции.
                    Можете вернуться позже.
                  </p>
                </div>
              </div>
            </div>
            <footer>
              <span>
                dayloom <span className="footer-separator">/</span> немного ясности в каждом дне
              </span>
              <span>{profile.data.timeZone} · .NET 10 + React</span>
            </footer>
          </div>
        ) : null}
      </main>
      {profile.data && profileOpen && (
        <ProfileModal
          key={`${profile.data.name}-${profile.data.birthDate}`}
          profile={profile.data}
          opened={profileOpen}
          close={() => setProfileOpen(false)}
        />
      )}
    </div>
  );
}
