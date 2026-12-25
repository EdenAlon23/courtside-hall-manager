import { lazy, Suspense } from 'react'
import { BrowserRouter, Route, Routes } from 'react-router'
import { BallLoader } from './components/BallLoader'
import { AppShell } from './components/AppShell'
import { PageErrorBoundary } from './components/PageErrorBoundary'
import { RequireAuth } from './components/RequireAuth'
import { AuthProvider } from './context/AuthContext'
import { CalendarPage } from './pages/CalendarPage'
import { HomePage } from './pages/HomePage'
import { LoginPage } from './pages/LoginPage'
import { NotFoundPage } from './pages/NotFoundPage'

// The landing, calendar and login pages ship in the main bundle; everything behind a login loads on demand,
// so a first-time visitor downloads less JavaScript.
const AuditLogPage = lazy(() => import('./pages/AuditLogPage').then((m) => ({ default: m.AuditLogPage })))
const BookingsPage = lazy(() => import('./pages/BookingsPage').then((m) => ({ default: m.BookingsPage })))
const CourtsPage = lazy(() => import('./pages/CourtsPage').then((m) => ({ default: m.CourtsPage })))
const HallSettingsPage = lazy(() => import('./pages/HallSettingsPage').then((m) => ({ default: m.HallSettingsPage })))
const HallPage = lazy(() => import('./pages/HallPage').then((m) => ({ default: m.HallPage })))
const InboxPage = lazy(() => import('./pages/InboxPage').then((m) => ({ default: m.InboxPage })))
const MySchedulePage = lazy(() => import('./pages/MySchedulePage').then((m) => ({ default: m.MySchedulePage })))
const PaymentsPage = lazy(() => import('./pages/PaymentsPage').then((m) => ({ default: m.PaymentsPage })))
const PrivacyPage = lazy(() => import('./pages/PrivacyPage').then((m) => ({ default: m.PrivacyPage })))
const ProfilePage = lazy(() => import('./pages/ProfilePage').then((m) => ({ default: m.ProfilePage })))
const RegisterPage = lazy(() => import('./pages/RegisterPage').then((m) => ({ default: m.RegisterPage })))
const StatsPage = lazy(() => import('./pages/StatsPage').then((m) => ({ default: m.StatsPage })))
const TeamPage = lazy(() => import('./pages/TeamPage').then((m) => ({ default: m.TeamPage })))
const TeamsPage = lazy(() => import('./pages/TeamsPage').then((m) => ({ default: m.TeamsPage })))
const UserAdminPage = lazy(() => import('./pages/UserAdminPage').then((m) => ({ default: m.UserAdminPage })))
const UtilizationReportPage = lazy(() => import('./pages/UtilizationReportPage').then((m) => ({ default: m.UtilizationReportPage })))

export function App() {
  return (
    <BrowserRouter>
      <AuthProvider>
        <AppShell>
          <PageErrorBoundary>
            <Suspense fallback={<BallLoader />}>
              <Routes>
                <Route path="/" element={<HomePage />} />
                <Route path="/login" element={<LoginPage />} />
                <Route path="/register" element={<RegisterPage />} />
                <Route path="/privacy" element={<PrivacyPage />} />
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
                  path="/admin/audit"
                  element={
                    <RequireAuth roles={['Admin']}>
                      <AuditLogPage />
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
                  path="/admin/utilization"
                  element={
                    <RequireAuth roles={['Admin']}>
                      <UtilizationReportPage />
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
                  path="/stats"
                  element={
                    <RequireAuth>
                      <StatsPage />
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
                <Route
                  path="/profile"
                  element={
                    <RequireAuth>
                      <ProfilePage />
                    </RequireAuth>
                  }
                />
                <Route path="/hall" element={<HallPage />} />
                <Route path="/courts" element={<CourtsPage />} />
                <Route
                  path="/admin/settings"
                  element={
                    <RequireAuth roles={['Admin']}>
                      <HallSettingsPage />
                    </RequireAuth>
                  }
                />
                <Route
                  path="/admin/users"
                  element={
                    <RequireAuth roles={['Admin']}>
                      <UserAdminPage />
                    </RequireAuth>
                  }
                />
                <Route path="*" element={<NotFoundPage />} />
              </Routes>
            </Suspense>
          </PageErrorBoundary>
        </AppShell>
      </AuthProvider>
    </BrowserRouter>
  )
}
