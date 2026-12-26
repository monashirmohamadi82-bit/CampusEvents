
import HomePage from './pages/HomePage'
import EmailConfirmationPage from './pages/EmailConfirmationPage'
import AccountReactivationPage from './pages/AccountReactivationPage'
import AuthPage from './features/authentication/AuthPage'
import StudentDashboard from './pages/StudentDashboard'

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

  if (path.endsWith('/login') || path.endsWith('/register')) {
    return <AuthPage />
  }

  return <HomePage />
}

export default App
