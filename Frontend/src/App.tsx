import { useEffect, useState } from 'react'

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
      <h1>تأیید ایمیل</h1>
      {state === 'ready' && (
        <>
          <p>برای فعال‌کردن حساب کاربری، نشانی ایمیل خود را تأیید کنید.</p>
          <button onClick={confirmEmail}>تأیید ایمیل</button>
        </>
      )}
      {state === 'loading' && <p>در حال تأیید ایمیل…</p>}
      {state === 'confirmed' && <p>نشانی ایمیل شما با موفقیت تأیید شد.</p>}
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

function App() {
  if (window.location.pathname.endsWith('/confirm-email')) {
    return <EmailConfirmationPage />
  }

  return (
    <main>
      <h1>Campus Events</h1>
      <p>Frontend scaffold is ready.</p>
    </main>
  )
}

export default App
