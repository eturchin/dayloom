import { useState } from 'react';
import {
  ActionIcon,
  Alert,
  Button,
  Checkbox,
  Modal,
  Progress,
  Skeleton,
  TextInput,
  Tooltip,
} from '@mantine/core';
import { Archive, Plus, Sprout } from 'lucide-react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { addDays, api, dateLabel } from './api';
import type { Habit } from './api';

export default function HabitsPanel({
  date,
  selectDate,
}: {
  date: string;
  selectDate: (date: string) => void;
}) {
  const client = useQueryClient();
  const [name, setName] = useState('');
  const [archive, setArchive] = useState<Habit | null>(null);
  const query = useQuery({
    queryKey: ['habits', date],
    queryFn: () => api<Habit[]>(`/habits?date=${date}`),
  });
  const create = useMutation({
    mutationFn: (input: { name: string; startDate: string }) => api('/habits', 'POST', input),
    onSuccess: async () => {
      setName('');
      await client.invalidateQueries({ queryKey: ['habits'] });
    },
  });
  const complete = useMutation({
    mutationFn: (input: { id: string; date: string; completed: boolean }) =>
      api(`/habits/${input.id}/completion/${input.date}`, 'PUT', { completed: input.completed }),
    onSuccess: () => client.invalidateQueries({ queryKey: ['habits'] }),
  });
  const remove = useMutation({
    mutationFn: (input: { id: string; date: string }) =>
      api(`/habits/${input.id}?date=${input.date}`, 'DELETE'),
    onSuccess: async () => {
      setArchive(null);
      await client.invalidateQueries({ queryKey: ['habits'] });
    },
  });
  const done = query.data?.filter((h) => h.completed).length || 0;
  const count = query.data?.length || 0;
  return (
    <section className="tile habits" id="habits" aria-labelledby="habits-title">
      <div className="section-heading">
        <div className="heading-with-icon">
          <Sprout size={21} />
          <h2 id="habits-title">Маленькие шаги</h2>
        </div>
        <span className="quiet">
          {done} из {count}
        </span>
      </div>
      <p className="section-note">
        Привычки на {dateLabel(date)}. Каждый день — отдельная отметка.
      </p>
      <Progress
        value={count ? (done / count) * 100 : 0}
        size={5}
        mb="lg"
        aria-label="Выполнение привычек"
      />
      {query.isPending && (
        <>
          <Skeleton height={45} mb={10} />
          <Skeleton height={45} />
        </>
      )}
      {query.error && (
        <Alert color="red" title="Привычки не загрузились">
          <p>{query.error.message}</p>
          <Button variant="light" onClick={() => query.refetch()}>
            Повторить
          </Button>
        </Alert>
      )}
      {query.data?.length === 0 && (
        <div className="empty-habits">
          <Sprout size={30} />
          <p>Хороший день для новой привычки.</p>
          <span>Добавьте то, чему хотите уделить немного времени.</span>
        </div>
      )}
      <div className="habit-list">
        {query.data?.map((h) => (
          <div className="habit-row" key={h.id}>
            <div className="habit-main">
              <Checkbox
                label={h.name}
                checked={h.completed}
                disabled={complete.isPending}
                onChange={(e) =>
                  complete.mutate({ id: h.id, date, completed: e.currentTarget.checked })
                }
              />
              <Tooltip label="Убрать с завтрашнего дня, сохранив историю">
                <ActionIcon
                  variant="subtle"
                  color="gray"
                  aria-label={`Архивировать ${h.name}`}
                  onClick={() => setArchive(h)}
                >
                  <Archive size={16} />
                </ActionIcon>
              </Tooltip>
            </div>
            <div className="history-row">
              <span>14 дней</span>
              <div className="history-dots">
                {Array.from({ length: 14 }, (_, i) => addDays(date, i - 13)).map((d) => (
                  <Tooltip
                    key={d}
                    label={`${dateLabel(d)}: ${d < h.startDate ? 'ещё не создана' : h.history.includes(d) ? 'выполнено' : 'без отметки'}`}
                  >
                    <button
                      type="button"
                      className={`history-dot ${h.history.includes(d) ? 'done' : ''} ${d === date ? 'selected' : ''} ${d < h.startDate ? 'unavailable' : ''}`}
                      aria-label={`${h.name}, ${d}, ${h.history.includes(d) ? 'выполнено' : 'без отметки'}`}
                      onClick={() => selectDate(d)}
                    />
                  </Tooltip>
                ))}
              </div>
            </div>
          </div>
        ))}
      </div>
      <form
        className="habit-form"
        onSubmit={(e) => {
          e.preventDefault();
          if (name.trim()) create.mutate({ name: name.trim(), startDate: date });
        }}
      >
        <TextInput
          aria-label="Новая привычка"
          placeholder="Например, читать 20 минут"
          value={name}
          onChange={(e) => setName(e.currentTarget.value)}
          maxLength={100}
        />
        <Button
          type="submit"
          aria-label="Добавить привычку"
          loading={create.isPending}
          disabled={!name.trim()}
        >
          <Plus size={19} />
        </Button>
      </form>
      <Modal opened={!!archive} onClose={() => setArchive(null)} centered title="Убрать привычку?">
        <p>
          «{archive?.name}» останется в истории до {dateLabel(date)} включительно и исчезнет со
          следующего дня.
        </p>
        <Button
          color="red"
          loading={remove.isPending}
          onClick={() => archive && remove.mutate({ id: archive.id, date })}
        >
          Убрать в архив
        </Button>
      </Modal>
    </section>
  );
}
