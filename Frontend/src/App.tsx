import { useEffect, useState, type FormEvent } from 'react'

type ConfirmationState =
  | 'ready'
  | 'loading'
  | 'confirmed'
  | 'invalid-link'
  | 'failed'
  | 'configuration-missing'

function EmailConfirmationPage() {
  const [confirmation] = useState(() => {
    const query = new URLSearchParams(window.location.search)
    return {
      userId: query.get('userId') ?? '',
      token: query.get('token') ?? '',
      newEmail: query.get('newEmail') ?? undefined,
    }
  })
  const [state, setState] = useState<ConfirmationState>(
    confirmation.userId && confirmation.token ? 'ready' : 'invalid-link',
  )

  useEffect(() => {
    if (window.location.search) {
      window.history.replaceState(null, '', window.location.pathname)
    }
  }, [])

  async function confirmEmail() {
    const apiBaseUrl =
      import.meta.env.VITE_API_BASE_URL?.trim().replace(/\/+$/, '') ||
      (import.meta.env.DEV ? 'http://localhost:5290' : '')
    if (!apiBaseUrl) {
      setState('configuration-missing')
      return
    }

    setState('loading')
    try {
      const response = await fetch(`${apiBaseUrl}/api/auth/confirm-email`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(confirmation),
        referrerPolicy: 'no-referrer',
      })

      setState(response.ok ? 'confirmed' : 'failed')
    } catch {
      setState('failed')
    }
  }

  return (
    <main dir="rtl">
      <h1>{confirmation.newEmail ? 'تأیید ایمیل جدید' : 'تأیید ایمیل'}</h1>
      {state === 'ready' && (
        <>
          <p>
            {confirmation.newEmail
              ? `برای نهایی‌شدن تغییر ایمیل به ${confirmation.newEmail}، نشانی جدید را تأیید کنید.`
              : 'برای فعال‌کردن حساب کاربری، نشانی ایمیل خود را تأیید کنید.'}
          </p>
          <button onClick={confirmEmail}>
            {confirmation.newEmail ? 'تأیید ایمیل جدید' : 'تأیید ایمیل'}
          </button>
        </>
      )}
      {state === 'loading' && <p>در حال تأیید ایمیل…</p>}
      {state === 'confirmed' && (
        <p>
          {confirmation.newEmail
            ? 'نشانی ایمیل جدید شما با موفقیت تأیید و جایگزین شد.'
            : 'نشانی ایمیل شما با موفقیت تأیید شد.'}
        </p>
      )}
      {state === 'invalid-link' && <p>پیوند تأیید ناقص یا نامعتبر است.</p>}
      {state === 'failed' && (
        <p>این پیوند نامعتبر، منقضی یا قبلاً استفاده شده است. درخواست پیوند تأیید جدید کنید.</p>
      )}
      {state === 'configuration-missing' && (
        <p>نشانی سرویس تأیید ایمیل پیکربندی نشده است. با مدیر سامانه تماس بگیرید.</p>
      )}
    </main>
  )
}

function AccountReactivationPage() {
  const [requestEmail, setRequestEmail] = useState('')
  const [status, setStatus] = useState<'ready' | 'loading' | 'sent' | 'confirmed' | 'failed'>(
    'ready',
  )
  const [reactivation] = useState(() => {
    const query = new URLSearchParams(window.location.search)
    return {
      userId: query.get('userId') ?? '',
      token: query.get('token') ?? '',
    }
  })

  useEffect(() => {
    if (window.location.search) {
      window.history.replaceState(null, '', window.location.pathname)
    }
  }, [])

  async function submitRequest(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    await submitReactivationRequest()
  }

  async function submitReactivationRequest() {
    const apiBaseUrl =
      import.meta.env.VITE_API_BASE_URL?.trim().replace(/\/+$/, '') ||
      (import.meta.env.DEV ? 'http://localhost:5290' : '')
    if (!apiBaseUrl) {
      setStatus('failed')
      return
    }

    setStatus('loading')
    try {
      const response = await fetch(
        `${apiBaseUrl}/api/auth/request-account-reactivation`,
        {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ email: requestEmail }),
          referrerPolicy: 'no-referrer',
        },
      )
      setStatus(response.ok ? 'sent' : 'failed')
    } catch {
      setStatus('failed')
    }
  }

  async function confirmReactivation() {
    const apiBaseUrl =
      import.meta.env.VITE_API_BASE_URL?.trim().replace(/\/+$/, '') ||
      (import.meta.env.DEV ? 'http://localhost:5290' : '')
    if (!apiBaseUrl) {
      setStatus('failed')
      return
    }

    setStatus('loading')
    try {
      const response = await fetch(`${apiBaseUrl}/api/auth/reactivate-account`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(reactivation),
        referrerPolicy: 'no-referrer',
      })
      setStatus(response.ok ? 'confirmed' : 'failed')
    } catch {
      setStatus('failed')
    }
  }

  const hasToken = Boolean(reactivation.userId && reactivation.token)

  return (
    <main dir="rtl">
      <h1>فعال‌سازی دوبارهٔ حساب</h1>
      {!hasToken && status === 'ready' && (
        <form onSubmit={submitRequest}>
          <label htmlFor="reactivation-email">ایمیل حساب</label>
          <input
            id="reactivation-email"
            type="email"
            autoComplete="email"
            required
            value={requestEmail}
            onChange={(event) => setRequestEmail(event.target.value)}
          />
          <button type="submit">دریافت پیوند فعال‌سازی</button>
        </form>
      )}
      {hasToken && status === 'ready' && (
        <>
          <p>برای فعال‌سازی دوبارهٔ حساب خود، پیوند ارسال‌شده به ایمیلتان را تأیید کنید.</p>
          <button onClick={confirmReactivation}>فعال‌سازی دوبارهٔ حساب</button>
        </>
      )}
      {status === 'loading' && <p>در حال انجام درخواست…</p>}
      {status === 'sent' && (
        <p>اگر حساب واجد شرایطی با این ایمیل وجود داشته باشد، پیوند فعال‌سازی ارسال می‌شود.</p>
      )}
      {status === 'confirmed' && (
        <p>حساب شما با موفقیت فعال شد. اکنون می‌توانید وارد سامانه شوید.</p>
      )}
      {status === 'failed' && (
        <p>درخواست انجام نشد. ممکن است پیوند نامعتبر یا منقضی شده باشد؛ دوباره تلاش کنید.</p>
      )}
    </main>
  )
}

function App() {
  if (window.location.pathname.endsWith('/confirm-email')) {
    return <EmailConfirmationPage />
  }
  if (window.location.pathname.endsWith('/reactivate-account')) {
    return <AccountReactivationPage />
  }

  return (
    <main>
      <h1>Campus Events</h1>
      <p>Frontend scaffold is ready.</p>
    </main>
  )
}

export default App
