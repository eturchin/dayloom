import { useState } from 'react';
import { DateInput } from '@mantine/dates';
import dayjs from 'dayjs';
import customParseFormat from 'dayjs/plugin/customParseFormat';
import { Button, Modal, TextInput, MultiSelect, Select, Alert, Stack, Text } from '@mantine/core';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { api, labels } from './api';
import type { Profile } from './api';
dayjs.extend(customParseFormat);

export default function ProfileModal({
  profile,
  opened,
  close,
}: {
  profile: Profile;
  opened: boolean;
  close: () => void;
}) {
  const [name, setName] = useState(profile.name);
  const [birthDate, setBirthDate] = useState(profile.birthDate || '');
  const [birthError, setBirthError] = useState<string | null>(null);
  const [interests, setInterests] = useState(profile.interests);
  const [timeZone, setTimeZone] = useState(profile.timeZone);
  const client = useQueryClient();
  const save = useMutation({
    mutationFn: () =>
      api<Profile>('/profile', 'PUT', { name, birthDate: birthDate || null, interests, timeZone }),
    onSuccess: async (data) => {
      client.setQueryData(['profile'], data);
      await Promise.all([
        client.invalidateQueries({ queryKey: ['news'] }),
        client.invalidateQueries({ queryKey: ['day'] }),
      ]);
      close();
    },
  });
  return (
    <Modal
      opened={opened}
      onClose={close}
      title="Ваш профиль"
      centered
      size="md"
      closeButtonProps={{ 'aria-label': 'Закрыть профиль' }}
    >
      <form
        onSubmit={(e) => {
          e.preventDefault();
          if (!birthError) save.mutate();
        }}
      >
        <Stack gap="md">
          <Text size="sm" c="dimmed">
            Один личный кабинет без регистрации. Изменения сохраняются на сервере. Все браузеры этой
            демоверсии используют общий профиль.
          </Text>
          <TextInput
            label="Как вас зовут"
            value={name}
            onChange={(e) => setName(e.currentTarget.value)}
            maxLength={60}
            required
          />
          <DateInput
            label="Дата рождения"
            description="Для возраста и развлекательного гороскопа"
            placeholder="ДД.ММ.ГГГГ"
            value={birthDate || null}
            onChange={(value) => {
              setBirthDate(value || '');
              if (value) setBirthError(null);
            }}
            onInput={(event) => {
              const value = event.currentTarget.value;
              const parsed = dayjs(value, 'DD.MM.YYYY', true);
              const iso = parsed.format('YYYY-MM-DD');
              setBirthError(
                !value
                  ? null
                  : !parsed.isValid()
                    ? 'Введите существующую дату в формате ДД.ММ.ГГГГ.'
                    : iso > profile.today ||
                        iso < dayjs(profile.today).subtract(120, 'year').format('YYYY-MM-DD')
                      ? 'Дата рождения не может быть в будущем; допустим возраст до 120 лет.'
                      : null,
              );
            }}
            error={birthError}
            clearButtonProps={{
              'aria-label': 'Очистить дату рождения',
              onClick: () => setBirthError(null),
            }}
            valueFormat="DD.MM.YYYY"
            dateParser={(value) => {
              const parsed = dayjs(value, 'DD.MM.YYYY', true);
              return parsed.isValid() ? parsed.format('YYYY-MM-DD') : null;
            }}
            maxDate={profile.today}
            minDate={dayjs(profile.today).subtract(120, 'year').format('YYYY-MM-DD')}
            clearable
          />
          <Select
            label="Часовой пояс"
            value={timeZone}
            onChange={(v) => v && setTimeZone(v)}
            allowDeselect={false}
            data={[
              { value: 'Europe/Minsk', label: 'Минск (UTC+3)' },
              { value: 'Europe/Moscow', label: 'Москва (UTC+3)' },
              { value: 'Europe/Berlin', label: 'Берлин' },
              { value: 'Asia/Almaty', label: 'Алматы' },
              { value: 'UTC', label: 'UTC' },
            ]}
          />
          <MultiSelect
            label="Ваши интересы"
            description="Измените темы — подборка сразу пересчитается"
            data={Object.entries(labels).map(([value, label]) => ({ value, label }))}
            value={interests}
            onChange={setInterests}
            searchable
            placeholder="Выберите темы"
          />
          {save.error && (
            <Alert color="red" role="alert">
              {save.error.message}
            </Alert>
          )}
          <Button type="submit" loading={save.isPending} disabled={!!birthError} size="md">
            Сохранить профиль
          </Button>
        </Stack>
      </form>
    </Modal>
  );
}
