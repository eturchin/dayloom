import { useState } from 'react';
import { Alert, Button, Collapse } from '@mantine/core';
import { Dices, MoonStar, Sparkles } from 'lucide-react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { api } from './api';
import type { Day, Profile } from './api';

export default function RitualsPanel({
  day,
  date,
  profile,
  editProfile,
}: {
  day: Day;
  date: string;
  profile: Profile;
  editProfile: () => void;
}) {
  const [horoscope, setHoroscope] = useState<{ date: string; text: string } | null>(null);
  const [historyOpen, setHistoryOpen] = useState(false);
  const client = useQueryClient();
  const tarot = useMutation({
    mutationFn: (d: string) => api(`/days/${d}/tarot`, 'POST'),
    onSuccess: (_, d) => client.invalidateQueries({ queryKey: ['day', d] }),
  });
  const dice = useMutation({
    mutationFn: (d: string) => api(`/days/${d}/dice`, 'POST'),
    onSuccess: (_, d) => client.invalidateQueries({ queryKey: ['day', d] }),
  });
  const stars = useMutation({
    mutationFn: async (d: string) => ({
      ...(await api<{ text: string }>(`/days/${d}/horoscope`)),
      date: d,
    }),
    onSuccess: setHoroscope,
  });
  return (
    <section className="rituals" id="rituals" aria-labelledby="rituals-title">
      <div className="section-heading">
        <h2 id="rituals-title">Немного случайности</h2>
        <Sparkles size={20} />
      </div>
      <p className="section-note">
        Развлечения, а не прогнозы или советы. Не используйте для важных решений.
      </p>
      <div className="ritual-block">
        <div className="ritual-heading">
          <MoonStar size={19} />
          <h3>Гороскоп {profile.zodiac && <span>· {profile.zodiac}</span>}</h3>
        </div>
        {!day.hasBirthday ? (
          <>
            <p>Укажите дату рождения, чтобы узнать свой знак.</p>
            <Button variant="light" size="xs" onClick={editProfile}>
              Открыть профиль
            </Button>
          </>
        ) : (
          <>
            {horoscope?.date === date ? (
              <p aria-live="polite">{horoscope.text}</p>
            ) : (
              <p>Спокойная подсказка для выбранного дня.</p>
            )}
            <Button
              variant="light"
              size="xs"
              loading={stars.isPending}
              onClick={() => stars.mutate(date)}
            >
              {horoscope?.date === date ? 'Открыть ещё раз' : 'Открыть гороскоп'}
            </Button>
          </>
        )}
      </div>
      <div className="ritual-block tarot-block">
        <div className="ritual-heading">
          <Sparkles size={19} />
          <h3>Карта дня</h3>
        </div>
        {day.tarot ? (
          <div className="tarot-result" aria-live="polite">
            <div className="tarot-mini" aria-hidden="true">
              {day.tarot.symbol}
            </div>
            <div>
              <h4>{day.tarot.name}</h4>
              <p>{day.tarot.meaning}</p>
            </div>
          </div>
        ) : (
          <div className="tarot-closed">
            <div className="card-back" aria-hidden="true">
              ✦
            </div>
            <div>
              <p>Небольшой повод взглянуть на день иначе.</p>
              <Button
                variant="light"
                size="xs"
                loading={tarot.isPending}
                onClick={() => tarot.mutate(date)}
              >
                Вытянуть карту
              </Button>
            </div>
          </div>
        )}
        <p className="rule">Одна случайная карта на день. При возвращении она останется той же.</p>
      </div>
      <div className="ritual-block dice-block">
        <div className="ritual-heading">
          <Dices size={19} />
          <h3>Бросок кубика</h3>
        </div>
        <div className="dice-action">
          {day.rolls.length ? (
            <span className="dice-face" role="img" aria-label={`Выпало ${day.rolls[0].value}`}>
              {['', '⚀', '⚁', '⚂', '⚃', '⚄', '⚅'][day.rolls[0].value]}
            </span>
          ) : (
            <span className="dice-placeholder" aria-hidden="true">
              <Dices size={34} />
            </span>
          )}
          <Button
            variant="light"
            size="xs"
            loading={dice.isPending}
            onClick={() => dice.mutate(date)}
          >
            {day.rolls.length ? 'Бросить ещё раз' : 'Бросить кубик'}
          </Button>
        </div>
        <p className="rule">
          От 1 до 6. Повторять можно сколько угодно; каждый бросок сохраняется за выбранный день.
        </p>
        {day.rolls.length > 0 && (
          <>
            <button
              className="text-button"
              onClick={() => setHistoryOpen(!historyOpen)}
              aria-expanded={historyOpen}
            >
              История бросков ({day.rolls.length})
            </button>
            <Collapse in={historyOpen}>
              <ol className="roll-history">
                {day.rolls.map((r) => (
                  <li key={r.id}>
                    <b>{r.value}</b>
                    <time>
                      {new Date(r.createdAt).toLocaleTimeString('ru-RU', {
                        timeZone: profile.timeZone,
                      })}
                    </time>
                  </li>
                ))}
              </ol>
            </Collapse>
          </>
        )}
      </div>
      {(tarot.error || dice.error || stars.error) && (
        <Alert color="red">
          {tarot.error?.message || dice.error?.message || stars.error?.message}
        </Alert>
      )}
    </section>
  );
}
