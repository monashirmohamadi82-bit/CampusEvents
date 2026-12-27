import './AuthPage.css'
import { useEffect, useState, type FormEvent } from 'react'
import { getApiBaseUrl } from '../../services/api'

type AuthMode = 'login' | 'register'

type ApiProblem = {
  title?: string
  detail?: string
  errors?: Record<string, string[]>
}

function AuthPage() {
  const [mode, setMode] = useState<AuthMode>(() =>
    window.location.pathname.endsWith('/register') ? 'register' : 'login'
  )
  const [loading, setLoading] = useState(false)
  const [message, setMessage] = useState('')
  const [error, setError] = useState('')

  const [identifier, setIdentifier] = useState('')
  const [password, setPassword] = useState('')

  const [firstName, setFirstName] = useState('')
  const [lastName, setLastName] = useState('')
  const [email, setEmail] = useState('')
  const [studentNumber, setStudentNumber] = useState('')
  const [fieldOfStudy, setFieldOfStudy] = useState('')
  const [studyLevel, setStudyLevel] = useState('Bachelor')
  const [specialization, setSpecialization] = useState('')
  type RecoveryStep = 'none' | 'email' | 'code' | 'password'

  const [recoveryStep, setRecoveryStep] = useState<RecoveryStep>('none')
  const [recoveryEmail, setRecoveryEmail] = useState('')
  const [recoveryCode, setRecoveryCode] = useState('')
  const [resetToken, setResetToken] = useState('')
  const [newPassword, setNewPassword] = useState('')
  const [confirmNewPassword, setConfirmNewPassword] = useState('')
  const [codeExpiresAt, setCodeExpiresAt] = useState<number | null>(null)
  const [remainingSeconds, setRemainingSeconds] = useState(0)

  useEffect(() => {
    if (recoveryStep !== 'code' || codeExpiresAt === null) {
      return
    }

    const updateTimer = () => {
      const remaining = Math.max(
        0,
        Math.ceil((codeExpiresAt - Date.now()) / 1000),
      )

      setRemainingSeconds(remaining)
    }

    updateTimer()

    const timerId = window.setInterval(updateTimer, 1000)

    return () => window.clearInterval(timerId)
  }, [recoveryStep, codeExpiresAt])
  function changeMode(nextMode: AuthMode) {
    window.location.href = nextMode === 'register' ? '/register' : '/login'
  }


  async function getApiError(response: Response) {
    try {
      const problem = (await response.json()) as ApiProblem
      const details = [
        ...Object.values(problem.errors ?? {}).flat(),
        problem.detail,
      ].filter(Boolean) as string[]

      const translations: Record<string, string> = {
        'The request is invalid.': 'اطلاعات واردشده معتبر نیست.',
        'The email field is required.': 'وارد کردن ایمیل الزامی است.',
        'The password field is required.': 'وارد کردن رمز عبور الزامی است.',
        'The FirstName field is required.': 'وارد کردن نام الزامی است.',
        'The LastName field is required.': 'وارد کردن نام خانوادگی الزامی است.',
        'The StudentNumber field is required.': 'وارد کردن شماره دانشجویی الزامی است.',
        'The FieldOfStudy field is required.': 'وارد کردن رشته تحصیلی الزامی است.',
        'The Email field is not a valid e-mail address.': 'فرمت ایمیل معتبر نیست.',
        'این نشانی ایمیل برای ساخت حساب قابل استفاده نیست.':
          'این ایمیل قبلاً ثبت شده یا قابل استفاده نیست.',
        'این شماره دانشجویی قبلاً برای یک حساب کاربری ثبت شده است. برای دسترسی دوباره، فرایند فعال‌سازی همان حساب را دنبال کنید.':
          'این شماره دانشجویی قبلاً ثبت شده است. برای دسترسی دوباره، حساب قبلی را فعال کنید.',
        'ثبت‌نام موقتاً در دسترس نیست. لطفاً بعداً دوباره تلاش کنید.':
          'ثبت‌نام در حال حاضر امکان‌پذیر نیست. لطفاً بعداً تلاش کنید.',
        'اطلاعات ورود نامعتبر است یا امکان ورود به حساب وجود ندارد.':
          'ایمیل یا شماره دانشجویی و رمز عبور صحیح نیست، یا حساب شما هنوز فعال نشده است.',
      }

      const translated = details.map(
        (detail) => translations[detail] ?? detail,
      )

      return translated.join(' ') || 'درخواست انجام نشد. لطفاً دوباره تلاش کنید.'
    } catch {
      return 'ارتباط با سرور برقرار نشد. لطفاً دوباره تلاش کنید.'
    }
  }


  async function submitLogin(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setLoading(true)
    setError('')
    setMessage('')

    const apiBaseUrl = getApiBaseUrl()

    if (!apiBaseUrl) {
      setError('نشانی سرور تنظیم نشده است.')
      setLoading(false)
      return
    }

    try {
      const response = await fetch(`${apiBaseUrl}/api/auth/login`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        credentials: 'include',
        body: JSON.stringify({
          identifier: identifier.trim(),
          password,
        }),
      })

      if (!response.ok) {
        setError(await getApiError(response))
        return
      }

      const session = await response.json()

      sessionStorage.setItem('accessToken', session.accessToken)

      sessionStorage.setItem(
        'userName',
        `${session.user?.firstName ?? ''} ${session.user?.lastName ?? ''}`.trim()
      )

      const role = session.user?.role

      if (role === 3 || role === 'Admin') {
        window.location.href = '/admin/dashboard'
      } else if (role === 2 || role === 'Organizer') {
        window.location.href = '/organizer/dashboard'
      } else if (role === 1 || role === 'Student') {
        window.location.href = '/student/dashboard'
      } else {
        setError('نقش حساب کاربری مشخص نیست.')
        sessionStorage.removeItem('accessToken')
        return
      }
      setMessage(
        `ورود موفق بود. خوش آمدید ${session.user?.email ?? ''}`,
      )
    } catch {
      setError('ارتباط با سرور برقرار نشد. از روشن بودن Backend مطمئن شوید.')
    } finally {
      setLoading(false)
    }
  }

  async function requestPasswordReset(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setLoading(true)
    setError('')
    setMessage('')

    try {
      const response = await fetch(`${getApiBaseUrl()}/api/auth/forgot-password`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ email: recoveryEmail.trim() }),
      })

      if (!response.ok) {
        setError(await getApiError(response))
        return
      }

      setCodeExpiresAt(Date.now() + 5 * 60 * 1000)
      setRemainingSeconds(300)
      setRecoveryStep('code')
      setMessage('اگر این ایمیل در سامانه ثبت شده باشد، کد بازیابی برای آن ارسال می‌شود.')
    } catch {
      setError('ارتباط با سرور برقرار نشد. دوباره تلاش کنید.')
    } finally {
      setLoading(false)
    }
  }

  async function verifyPasswordResetCode(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setLoading(true)
    setError('')
    setMessage('')

    try {
      const response = await fetch(`${getApiBaseUrl()}/api/auth/verify-reset-code`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          email: recoveryEmail.trim(),
          code: recoveryCode.trim(),
        }),
      })

      if (!response.ok) {
        setError(await getApiError(response))
        return
      }

      const result = await response.json()
      setResetToken(result.resetToken)
      setRecoveryStep('password')
      setMessage('کد تأیید شد. اکنون رمز عبور جدید را وارد کنید.')
    } catch {
      setError('ارتباط با سرور برقرار نشد. دوباره تلاش کنید.')
    } finally {
      setLoading(false)
    }
  }

  async function submitNewPassword(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setLoading(true)
    setError('')
    setMessage('')

    if (newPassword !== confirmNewPassword) {
      setError('رمز عبور و تکرار آن یکسان نیستند.')
      setLoading(false)
      return
    }

    try {
      const response = await fetch(`${getApiBaseUrl()}/api/auth/reset-password`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          email: recoveryEmail.trim(),
          resetToken,
          newPassword,
          confirmPassword: confirmNewPassword,
        }),
      })

      if (!response.ok) {
        setError(await getApiError(response))
        return
      }

      setRecoveryStep('none')
      setMode('login')
      setPassword('')
      setNewPassword('')
      setConfirmNewPassword('')
      setRecoveryCode('')
      setResetToken('')
      setMessage('رمز عبور با موفقیت تغییر کرد. اکنون می‌توانید وارد سامانه شوید.')
    } catch {
      setError('ارتباط با سرور برقرار نشد. دوباره تلاش کنید.')
    } finally {
      setLoading(false)
    }
  }

  async function submitRegistration(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setLoading(true)
    setError('')
    setMessage('')

    const apiBaseUrl = getApiBaseUrl()

    if (!apiBaseUrl) {
      setError('نشانی سرور تنظیم نشده است.')
      setLoading(false)
      return
    }

    try {
      const response = await fetch(`${apiBaseUrl}/api/auth/register`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          firstName: firstName.trim(),
          lastName: lastName.trim(),
          email: email.trim(),
          password,
          studentNumber: studentNumber.trim(),
          fieldOfStudy: fieldOfStudy.trim(),
          studyLevel,
          specialization: specialization.trim() || null,
        }),
      })

      if (!response.ok) {
        setError(await getApiError(response))
        return
      }

      setMessage(
        'ثبت‌نام با موفقیت انجام شد. برای فعال‌سازی حساب، ایمیل خود را بررسی و پیوند تأیید را باز کنید.',
      )
    } catch {
      setError('ارتباط با سرور برقرار نشد. دوباره تلاش کنید.')
    } finally {
      setLoading(false)
    }
  }

  return (
    <main className="account-page" dir="rtl">
      <section className="account-card auth-card">
        <a className="auth-home-link" href="/">
          ← بازگشت به صفحه اصلی
        </a>

        <img
          className="auth-university-logo"
          src="/university-of-kurdistan-logo.png"
          alt="لوگوی دانشگاه کردستان"
        />
        <h1>Campus.Events</h1>
        <p className="auth-description">
          به سامانه رویدادهای دانشگاه کردستان خوش آمدید.
        </p>

        <div className="auth-tabs">
          <a
            href="/login"
            className={mode === 'login' ? 'auth-tab active' : 'auth-tab'}
          >
            ورود
          </a>

          <a
            href="/register"
            className={mode === 'register' ? 'auth-tab active' : 'auth-tab'}
          >
            ثبت‌نام دانشجو
          </a>
        </div>

        {error && <div className="auth-message error">{error}</div>}
        {message && <div className="auth-message success">{message}</div>}

        {mode === 'login' && recoveryStep === 'none' && (
          <form onSubmit={submitLogin}>
            <label htmlFor="login-identifier">نام کاربری</label>
            <input
              id="login-identifier"
              value={identifier}
              onChange={(event) => setIdentifier(event.target.value)}
              autoComplete="username"
              maxLength={256}
              required
            />

            <label htmlFor="login-password">رمز عبور</label>
            <input
              id="login-password"
              type="password"
              value={password}
              onChange={(event) => setPassword(event.target.value)}
              autoComplete="current-password"
              required
            />

            <button
              type="button"
              className="forgot-password-link"
              onClick={() => {
                setRecoveryStep('email')
                setRecoveryEmail(identifier.includes('@') ? identifier : '')
                setError('')
                setMessage('')
              }}
            >
              فراموشی رمز عبور؟
            </button>

            <button className="primary-button" type="submit" disabled={loading}>
              {loading ? 'در حال ورود…' : 'ورود به سامانه'}
            </button>
          </form>
        )}

        {mode === 'login' && recoveryStep === 'email' && (
          <form onSubmit={requestPasswordReset}>
            <h2>بازیابی رمز عبور</h2>
            <p>ایمیل حساب کاربری خود را وارد کنید تا کد بازیابی برایتان ارسال شود.</p>

            <label htmlFor="recovery-email">آدرس ایمیل</label>
            <input
              id="recovery-email"
              type="email"
              value={recoveryEmail}
              onChange={(event) => setRecoveryEmail(event.target.value)}
              autoComplete="email"
              maxLength={256}
              required
            />

            <button className="primary-button" type="submit" disabled={loading}>
              {loading ? 'در حال ارسال...' : 'ارسال کد بازیابی'}
            </button>
          </form>
        )}

        {mode === 'login' && recoveryStep === 'code' && (
          <form onSubmit={verifyPasswordResetCode}>
            <h2>تأیید کد بازیابی</h2>
            <p>کد شش‌رقمی ارسال‌شده به ایمیل خود را وارد کنید.</p>

            <p>
              زمان باقی‌مانده اعتبار کد:
              <strong>
                {' '}
                {String(Math.floor(remainingSeconds / 60)).padStart(2, '0')}:
                {String(remainingSeconds % 60).padStart(2, '0')}
              </strong>
            </p>

            {remainingSeconds === 0 && (
              <p className="auth-message error">
                اعتبار کد به پایان رسیده است. لطفاً کد جدید درخواست کنید.
              </p>
            )}

            <label htmlFor="recovery-code">کد تأیید</label>
            <input
              id="recovery-code"
              value={recoveryCode}
              onChange={(event) => setRecoveryCode(event.target.value.replace(/\D/g, '').slice(0, 6))}
              inputMode="numeric"
              maxLength={6}
              pattern="[0-9]{6}"
              required
            />

            <button
              className="primary-button"
              type="submit"
              disabled={loading || remainingSeconds === 0}
            >
              {loading ? 'در حال بررسی...' : 'تأیید کد'}
            </button>
          </form>
        )}

        {mode === 'login' && recoveryStep === 'password' && (
          <form onSubmit={submitNewPassword}>
            <h2>تعیین رمز عبور جدید</h2>

            <label htmlFor="new-password">رمز عبور جدید</label>
            <input
              id="new-password"
              type="password"
              value={newPassword}
              onChange={(event) => setNewPassword(event.target.value)}
              autoComplete="new-password"
              maxLength={128}
              required
            />

            <label htmlFor="confirm-new-password">تکرار رمز عبور جدید</label>
            <input
              id="confirm-new-password"
              type="password"
              value={confirmNewPassword}
              onChange={(event) => setConfirmNewPassword(event.target.value)}
              autoComplete="new-password"
              maxLength={128}
              required
            />

            <button className="primary-button" type="submit" disabled={loading}>
              {loading ? 'در حال تغییر رمز...' : 'ثبت رمز عبور جدید'}
            </button>
          </form>
        )}

        {mode === 'register' && !message && (
          <form onSubmit={submitRegistration}>
            <label htmlFor="register-first-name">نام</label>
            <input
              id="register-first-name"
              value={firstName}
              onChange={(event) => setFirstName(event.target.value)}
              maxLength={100}
              autoComplete="given-name"
              required
            />

            <label htmlFor="register-last-name">نام خانوادگی</label>
            <input
              id="register-last-name"
              value={lastName}
              onChange={(event) => setLastName(event.target.value)}
              maxLength={100}
              autoComplete="family-name"
              required
            />

            <label htmlFor="register-email">ایمیل</label>
            <input
              id="register-email"
              type="email"
              value={email}
              onChange={(event) => setEmail(event.target.value)}
              maxLength={256}
              autoComplete="email"
              required
            />

            <label htmlFor="register-student-number">شماره دانشجویی</label>
            <input
              id="register-student-number"
              value={studentNumber}
              onChange={(event) => setStudentNumber(event.target.value)}
              maxLength={64}
              required
            />

            <label htmlFor="register-field">رشته تحصیلی</label>
            <input
              id="register-field"
              value={fieldOfStudy}
              onChange={(event) => setFieldOfStudy(event.target.value)}
              maxLength={150}
              required
            />

            <label htmlFor="register-study-level">مقطع تحصیلی</label>
            <select
              id="register-study-level"
              value={studyLevel}
              onChange={(event) => setStudyLevel(event.target.value)}
              required
            >
              <option value="Associate">کاردانی</option>
              <option value="Bachelor">کارشناسی</option>
              <option value="Master">کارشناسی ارشد</option>
              <option value="Doctorate">دکتری</option>
            </select>

            <label htmlFor="register-specialization">گرایش (اختیاری)</label>
            <input
              id="register-specialization"
              value={specialization}
              onChange={(event) => setSpecialization(event.target.value)}
              maxLength={150}
            />

            <label htmlFor="register-password">رمز عبور</label>
            <input
              id="register-password"
              type="password"
              value={password}
              onChange={(event) => setPassword(event.target.value)}
              autoComplete="new-password"
              maxLength={128}
              required
            />

            <button className="primary-button" type="submit" disabled={loading}>
              {loading ? 'در حال ثبت‌نام…' : 'ایجاد حساب دانشجویی'}
            </button>
          </form>
        )}

        {message && (
          <button
            className="primary-button auth-back-button"
            onClick={() => changeMode('login')}
          >
            بازگشت به ورود
          </button>
        )}
      </section>
    </main>
  )
}

export default AuthPage