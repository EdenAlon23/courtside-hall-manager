import { BrowserRouter, Route, Routes } from 'react-router'
import { AppShell } from './components/AppShell'
import { RequireAuth } from './components/RequireAuth'
import { AuthProvider } from './context/AuthContext'
import { BookingsPage } from './pages/BookingsPage'
import { CalendarPage } from './pages/CalendarPage'
import { CourtsPage } from './pages/CourtsPage'
import { HallSettingsPage } from './pages/HallSettingsPage'
import { HomePage } from './pages/HomePage'
import { InboxPage } from './pages/InboxPage'
import { LoginPage } from './pages/LoginPage'
import { MySchedulePage } from './pages/MySchedulePage'
import { NotFoundPage } from './pages/NotFoundPage'
import { PaymentsPage } from './pages/PaymentsPage'
import { RegisterPage } from './pages/RegisterPage'
import { TeamPage } from './pages/TeamPage'
import { TeamsPage } from './pages/TeamsPage'

export function App() {
  return (
    <BrowserRouter>
      <AuthProvider>
        <AppShell>
          <Routes>
            <Route path="/" element={<HomePage />} />
            <Route path="/login" element={<LoginPage />} />
            <Route path="/register" element={<RegisterPage />} />
            <Route path="/calendar" element={<CalendarPage />} />
            <Route
              path="/bookings"
              element={
                <RequireAuth roles={['Admin', 'Coach']}>
                  <BookingsPage />
                </RequireAuth>
              }
            />
            <Route
              path="/admin/payments"
              element={
                <RequireAuth roles={['Admin']}>
                  <PaymentsPage />
                </RequireAuth>
              }
            />
            <Route
              path="/teams"
              element={
                <RequireAuth roles={['Admin', 'Coach']}>
                  <TeamsPage />
                </RequireAuth>
              }
            />
            <Route
              path="/teams/:id"
              element={
                <RequireAuth roles={['Admin', 'Coach']}>
                  <TeamPage />
                </RequireAuth>
              }
            />
            <Route
              path="/schedule"
              element={
                <RequireAuth>
                  <MySchedulePage />
                </RequireAuth>
              }
            />
            <Route
              path="/inbox"
              element={
                <RequireAuth>
                  <InboxPage />
                </RequireAuth>
              }
            />
            <Route path="/courts" element={<CourtsPage />} />
            <Route
              path="/admin/settings"
              element={
                <RequireAuth roles={['Admin']}>
                  <HallSettingsPage />
                </RequireAuth>
              }
            />
            <Route path="*" element={<NotFoundPage />} />
          </Routes>
        </AppShell>
      </AuthProvider>
    </BrowserRouter>
  )
}
