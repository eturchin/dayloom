import { useState } from 'react';
import {
  Accordion,
  Alert,
  Badge,
  Button,
  Checkbox,
  Collapse,
  Skeleton,
  Tooltip,
} from '@mantine/core';
import {
  ArrowDown,
  ArrowUp,
  ArrowUpRight,
  Check,
  ChevronDown,
  Info,
  Newspaper,
  RefreshCw,
  SlidersHorizontal,
  ThumbsDown,
  ThumbsUp,
} from 'lucide-react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { notifications } from '@mantine/notifications';
import { api, labels, timeAgo } from './api';
import type { News, Profile, Article } from './api';

export default function NewsPanel({
  profile,
  editProfile,
}: {
  profile: Profile;
  editProfile: () => void;
}) {
  const client = useQueryClient();
  const [adaptationOpen, setAdaptationOpen] = useState(false);
  const [sourcesOpen, setSourcesOpen] = useState(false);
  const [limit, setLimit] = useState(6);
  const [previous, setPrevious] = useState<Record<string, number>>({});
  const [change, setChange] = useState('');
  const [confirmReset, setConfirmReset] = useState(false);
  const query = useQuery({
    queryKey: ['news'],
    queryFn: () => api<News>('/news'),
    refetchInterval: (q) => (q.state.data?.refreshing ? 3000 : 60000),
  });
  const rememberOrder = () =>
    setPrevious(Object.fromEntries(query.data?.items.map((a, i) => [a.id, i]) || []));
  const feedback = useMutation({
    mutationFn: (input: { id: string; vote: number }) =>
      api(`/news/${input.id}/feedback`, 'PUT', { vote: input.vote }),
    onSuccess: async () => {
      await client.invalidateQueries({ queryKey: ['news'] });
      setChange('Порядок пересчитан после вашей реакции. Изменения позиций отмечены в списке.');
    },
  });
  const interests = useMutation({
    mutationFn: (values: string[]) =>
      api<Profile>('/profile', 'PUT', { ...profile, interests: values }),
    onSuccess: async (p) => {
      client.setQueryData(['profile'], p);
      await client.invalidateQueries({ queryKey: ['news'] });
      setChange('Интересы сохранены. Подборка пересчитана по новым темам.');
    },
  });
  const refresh = useMutation({
    mutationFn: () => api('/news/refresh', 'POST'),
    onSuccess: async () => {
      await client.invalidateQueries({ queryKey: ['news'] });
      notifications.show({
        title: 'Проверка источников завершена',
        message: 'Результат и время последнего получения видны в статусах источников.',
      });
    },
  });
  const reset = useMutation({
    mutationFn: () => api('/adaptation/reset', 'POST'),
    onSuccess: async () => {
      setConfirmReset(false);
      await client.invalidateQueries({ queryKey: ['news'] });
      setChange('Реакции удалены, все обученные веса равны нулю. Ваши интересы сохранены.');
    },
  });
  const vote = (a: Article, value: number) => {
    rememberOrder();
    feedback.mutate({ id: a.id, vote: a.vote === value ? 0 : value });
  };
  const data = query.data;
  return (
    <section className="tile news" id="news" aria-labelledby="news-title">
      <div className="section-heading">
        <div className="heading-with-icon">
          <Newspaper size={21} />
          <h2 id="news-title">Мир за окном</h2>
        </div>
        <Tooltip label="Обновить реальные RSS-ленты">
          <ActionRefresh
            loading={refresh.isPending || !!data?.refreshing}
            onClick={() => refresh.mutate()}
          />
        </Tooltip>
      </div>
      <div className="news-intro">
        <p className="section-note">
          Настоящие новости, подобранные по вашим интересам.
          <br />
          Лента всегда актуальная и не зависит от даты в календаре.
        </p>
        <Button
          variant="subtle"
          size="xs"
          leftSection={<SlidersHorizontal size={15} />}
          onClick={() => setAdaptationOpen(!adaptationOpen)}
          aria-expanded={adaptationOpen}
        >
          Как работает подборка
        </Button>
      </div>
      <div className="interest-chips" aria-label="Интересы для новостей">
        {Object.entries(labels).map(([id, label]) => (
          <Checkbox
            key={id}
            className="interest-choice"
            label={label}
            checked={profile.interests.includes(id)}
            disabled={interests.isPending}
            onChange={() => {
              rememberOrder();
              interests.mutate(
                profile.interests.includes(id)
                  ? profile.interests.filter((i) => i !== id)
                  : [...profile.interests, id],
              );
            }}
          />
        ))}
      </div>
      {change && (
        <div className="ranking-status" role="status">
          <Check size={16} />
          {change}
        </div>
      )}
      <Collapse in={adaptationOpen}>
        <div className="adaptation-box">
          <h3>Вы управляете порядком</h3>
          <p>
            Интересы дают +30 за каждую совпавшую тему. Свежесть — от 0 до 20 за последние 72 часа.
            Реакция на конкретную новость — +40 или −40. Нажмите повторно, чтобы снять её.
          </p>
          <p>
            Каждая реакция также меняет вес каждой темы новости на ±4. Вес ограничен от −20 до +20.
            Замена реакции пересчитывает вклад; повторные нажатия его не накапливают.
          </p>
          <div className="weights" aria-label="Обученные веса тем">
            {Object.entries(labels).map(([id, label]) => (
              <span key={id}>
                {label}
                <b className={(data?.weights[id] || 0) < 0 ? 'negative' : ''}>
                  {(data?.weights[id] || 0) > 0 ? '+' : ''}
                  {data?.weights[id] || 0}
                </b>
              </span>
            ))}
          </div>
          <p className="rule">
            Реакций: {data?.reactionCount || 0}. Начальные веса: 0. Возраст и знак зодиака не влияют
            на новости. Классификация по ключевым словам может ошибаться. Ранжируем до 500 последних
            статей, показываем 40 лучших.
          </p>
          <div className="adaptation-actions">
            <Button variant="subtle" size="xs" onClick={editProfile}>
              Изменить профиль
            </Button>
            {!confirmReset ? (
              <Button variant="subtle" color="red" size="xs" onClick={() => setConfirmReset(true)}>
                Сбросить адаптацию
              </Button>
            ) : (
              <>
                <span>Удалить все реакции?</span>
                <Button
                  color="red"
                  size="xs"
                  loading={reset.isPending}
                  onClick={() => {
                    rememberOrder();
                    reset.mutate();
                  }}
                >
                  Да, сбросить
                </Button>
                <Button variant="subtle" size="xs" onClick={() => setConfirmReset(false)}>
                  Отмена
                </Button>
              </>
            )}
          </div>
          {data?.adaptationResetAt && (
            <p className="rule">
              Последний сброс:{' '}
              {new Date(data.adaptationResetAt).toLocaleString('ru-RU', {
                timeZone: profile.timeZone,
              })}
            </p>
          )}
        </div>
      </Collapse>
      <button
        className="source-toggle"
        onClick={() => setSourcesOpen(!sourcesOpen)}
        aria-expanded={sourcesOpen}
      >
        <span className={`status-dot ${data?.sources.some((s) => s.error) ? 'warning' : ''}`} />
        {data?.sources.filter((s) => s.lastSuccessAt && !s.error).length || 0} из 3 источников
        доступны <ChevronDown size={14} />
      </button>
      <Collapse in={sourcesOpen}>
        <div className="sources">
          {data?.sources.map((s) => (
            <div key={s.id}>
              <a href={s.url} target="_blank" rel="noreferrer">
                {s.name} <ArrowUpRight size={13} />
              </a>
              <span>
                {s.lastSuccessAt
                  ? `Получено ${timeAgo(s.lastSuccessAt)}`
                  : 'Успешных загрузок ещё нет'}
              </span>
              {s.error ? (
                <p className="source-error">{s.error}</p>
              ) : s.lastSuccessAt && Date.now() - new Date(s.lastSuccessAt).getTime() > 1800000 ? (
                <p className="source-error">Данные старше 30 минут. Обновите источники.</p>
              ) : null}
            </div>
          ))}
          <p className="rule">
            Автообновление раз в 15 минут; ручная проверка не чаще раза в минуту. При ошибке
            доступен последний успешный кэш. Внешним источникам отправляется только запрос RSS — без
            вашего профиля.
          </p>
        </div>
      </Collapse>
      {query.isPending && (
        <div className="news-skeleton">
          {[1, 2, 3].map((i) => (
            <div key={i}>
              <Skeleton height={12} width="25%" />
              <Skeleton height={24} mt={14} />
              <Skeleton height={14} mt={10} width="75%" />
            </div>
          ))}
        </div>
      )}
      {query.error && (
        <Alert color="red" title="Лента не загрузилась">
          <p>{query.error.message}</p>
          <Button variant="light" onClick={() => query.refetch()}>
            Повторить запрос
          </Button>
        </Alert>
      )}
      {data?.sources.some((s) => s.error) && (
        <Alert
          className="feed-alert"
          color="yellow"
          icon={<Info size={18} />}
          title="Часть источников недоступна"
        >
          Показываем сохранённые статьи, если они есть.{' '}
          <button className="text-button" onClick={() => setSourcesOpen(true)}>
            Посмотреть статусы
          </button>
        </Alert>
      )}
      {data && data.items.length === 0 && (
        <div className="empty-news">
          <Newspaper size={32} />
          <h3>{data.refreshing ? 'Загружаем первые новости' : 'Пока нет полученных новостей'}</h3>
          <p>
            {data.refreshing
              ? 'Запрашиваем три реальных источника. Это может занять до 15 секунд.'
              : 'Проверьте соединение и статусы источников, затем повторите загрузку. Вымышленных статей здесь нет.'}
          </p>
          {!data.refreshing && (
            <Button variant="light" loading={refresh.isPending} onClick={() => refresh.mutate()}>
              Загрузить новости
            </Button>
          )}
        </div>
      )}
      <div className="news-list">
        {data?.items.slice(0, limit).map((a, i) => {
          const shift = previous[a.id] === undefined ? 0 : previous[a.id] - i;
          return (
            <article className="news-article" key={a.id}>
              <div className="article-meta">
                <span className={`source-symbol ${a.sourceId}`}>
                  {a.sourceId === 'habr' ? 'H' : a.sourceId === 'lenta' ? 'Л' : 'Э'}
                </span>
                <b>{data.sources.find((s) => s.id === a.sourceId)?.name}</b>
                <span>
                  {a.dateEstimated ? 'Дата публикации не указана' : timeAgo(a.publishedAt)}
                </span>
                <span className="rank">
                  #{i + 1}
                  {shift !== 0 && (
                    <span
                      className={shift > 0 ? 'rank-up' : 'rank-down'}
                      aria-label={`Изменение позиции ${shift > 0 ? 'вверх' : 'вниз'} на ${Math.abs(shift)}`}
                    >
                      {shift > 0 ? <ArrowUp size={12} /> : <ArrowDown size={12} />}{' '}
                      {Math.abs(shift)}
                    </span>
                  )}
                </span>
              </div>
              <a className="article-title" href={a.url} target="_blank" rel="noreferrer">
                {a.title}
                <ArrowUpRight size={17} />
              </a>
              <p className="article-summary">
                {a.summary || 'Читайте материал на сайте источника.'}
              </p>
              <div className="article-topics">
                {a.topics.map((t) => (
                  <Badge
                    key={t}
                    size="xs"
                    variant="light"
                    color={profile.interests.includes(t) ? 'ocean' : 'gray'}
                  >
                    {labels[t]}
                  </Badge>
                ))}
              </div>
              <div className="article-bottom">
                <Accordion variant="default" className="score-accordion">
                  <Accordion.Item value="score">
                    <Accordion.Control icon={<Info size={14} />}>
                      Почему здесь · {a.score.total.toFixed(1)} балла
                    </Accordion.Control>
                    <Accordion.Panel>
                      <dl className="score-details">
                        <div>
                          <dt>
                            Ваши интересы
                            {a.score.matchedInterests.length
                              ? `: ${a.score.matchedInterests.map((t) => labels[t]).join(', ')}`
                              : ': совпадений нет'}
                          </dt>
                          <dd>+{a.score.interests}</dd>
                        </div>
                        <div>
                          <dt>Обученные веса тем</dt>
                          <dd>{a.score.learning}</dd>
                        </div>
                        <div>
                          <dt>
                            {a.dateEstimated
                              ? 'Свежесть по времени получения (дата неизвестна)'
                              : 'Свежесть публикации'}
                          </dt>
                          <dd>+{a.score.freshness.toFixed(1)}</dd>
                        </div>
                        <div>
                          <dt>Ваша реакция на эту статью</dt>
                          <dd>{a.score.reaction}</dd>
                        </div>
                      </dl>
                      <p className="rule">
                        Получено {timeAgo(a.fetchedAt)}. При равных баллах выше более новая статья,
                        затем порядок по ID.
                      </p>
                    </Accordion.Panel>
                  </Accordion.Item>
                </Accordion>
              </div>
              <div className="reaction-actions">
                <Button
                  size="compact-xs"
                  variant={a.vote === 1 ? 'light' : 'subtle'}
                  aria-pressed={a.vote === 1}
                  leftSection={<ThumbsUp size={13} />}
                  disabled={feedback.isPending}
                  onClick={() => vote(a, 1)}
                >
                  Интересно
                </Button>
                <Button
                  size="compact-xs"
                  color={a.vote === -1 ? 'red' : 'gray'}
                  variant={a.vote === -1 ? 'light' : 'subtle'}
                  aria-pressed={a.vote === -1}
                  leftSection={<ThumbsDown size={13} />}
                  disabled={feedback.isPending}
                  onClick={() => vote(a, -1)}
                >
                  Не интересно
                </Button>
              </div>
            </article>
          );
        })}
      </div>
      {data && limit < data.items.length && (
        <Button className="load-more" variant="light" fullWidth onClick={() => setLimit(limit + 6)}>
          Показать ещё {Math.min(6, data.items.length - limit)} из {data.items.length - limit}
        </Button>
      )}
      <p className="news-footnote">
        Тексты и заголовки принадлежат источникам. Полные материалы открываются на их сайтах.
      </p>
    </section>
  );
}
function ActionRefresh({ loading, onClick, ...rest }: { loading: boolean; onClick: () => void }) {
  return (
    <Button
      {...rest}
      className="refresh-news"
      variant="subtle"
      size="xs"
      loading={loading}
      onClick={onClick}
      aria-label="Обновить новости"
    >
      <RefreshCw size={17} />
    </Button>
  );
}
