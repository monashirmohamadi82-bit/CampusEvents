
import HomePage from './pages/HomePage'
import EmailConfirmationPage from './pages/EmailConfirmationPage'
import AccountReactivationPage from './pages/AccountReactivationPage'
import AuthPage from './features/authentication/AuthPage'
import StudentDashboard from './pages/StudentDashboard'
import OrganizerDashboard from './pages/OrganizerDashboard'
import AdminDashboard from './pages/AdminDashboard'
import EventDetailsPage from './pages/EventDetailsPage'

function App() {
  const path = window.location.pathname

  if (path.endsWith('/confirm-email')) {
    return <EmailConfirmationPage />
  }

  if (path.endsWith('/reactivate-account')) {
    return <AccountReactivationPage />
  }

  if (path === '/student/dashboard') {
    return <StudentDashboard />
  }

  if (path === '/organizer/dashboard') {
    return <OrganizerDashboard />
  }
  if (path === '/admin/dashboard') {
    return <AdminDashboard />
  }
  if (path.startsWith('/events/')) {
    return <EventDetailsPage />
  }
  if (path.endsWith('/login') || path.endsWith('/register')) {
    return <AuthPage />
  }

  return <HomePage />
}

export default App
