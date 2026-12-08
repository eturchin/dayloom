import React from 'react';
import ReactDOM from 'react-dom/client';
import { MantineProvider, createTheme } from '@mantine/core';
import { Notifications, notifications } from '@mantine/notifications';
import { DatesProvider } from '@mantine/dates';
import { MutationCache, QueryClient, QueryClientProvider } from '@tanstack/react-query';
import 'dayjs/locale/ru';
import '@mantine/core/styles.css';
import '@mantine/dates/styles.css';
import '@mantine/notifications/styles.css';
import '@fontsource/manrope/400.css';
import '@fontsource/manrope/500.css';
import '@fontsource/manrope/600.css';
import '@fontsource/manrope/700.css';
import '@fontsource/manrope/800.css';
import '@fontsource/literata/400.css';
import '@fontsource/literata/500.css';
import App from './App';
import './styles.css';

const queryClient = new QueryClient({
  defaultOptions: {
    queries: { retry: 1, staleTime: 15000, refetchOnWindowFocus: false },
    mutations: { retry: false },
  },
  mutationCache: new MutationCache({
    onError: (error) =>
      notifications.show({
        color: 'red',
        title: 'Не удалось сохранить',
        message: error.message,
        autoClose: false,
      }),
  }),
});
const theme = createTheme({
  fontFamily: 'Manrope, sans-serif',
  primaryColor: 'ocean',
  colors: {
    ocean: [
      '#edf7f8',
      '#d8edf0',
      '#add6dd',
      '#80bfca',
      '#59aab9',
      '#3f9cae',
      '#2f8192',
      '#266b7a',
      '#205b68',
      '#194b57',
    ],
  },
  defaultRadius: 'md',
  headings: { fontFamily: 'Manrope, sans-serif', fontWeight: '800' },
  cursorType: 'pointer',
});
ReactDOM.createRoot(document.getElementById('root')!).render(
  <React.StrictMode>
    <QueryClientProvider client={queryClient}>
      <MantineProvider theme={theme}>
        <DatesProvider settings={{ locale: 'ru', firstDayOfWeek: 1 }}>
          <Notifications position="top-right" />
          <App />
        </DatesProvider>
      </MantineProvider>
    </QueryClientProvider>
  </React.StrictMode>,
);
