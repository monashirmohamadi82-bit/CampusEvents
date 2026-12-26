import './AccountPages.css'
import { useEffect, useState } from 'react'
import { getApiBaseUrl } from '../services/api'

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
    const apiBaseUrl = getApiBaseUrl()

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
    <main className="account-page" dir="rtl">
      <section className="account-card">
        <div className="account-logo">🎓</div>
        <h1>{confirmation.newEmail ? 'تأیید ایمیل جدید' : 'تأیید ایمیل'}</h1>

        {state === 'ready' && (
          <>
            <p>
              {confirmation.newEmail
                ? `برای نهایی‌شدن تغییر ایمیل به ${confirmation.newEmail}، نشانی جدید را تأیید کنید.`
                : 'برای فعال‌کردن حساب کاربری، نشانی ایمیل خود را تأیید کنید.'}
            </p>
            <button className="primary-button" onClick={confirmEmail}>
              {confirmation.newEmail ? 'تأیید ایمیل جدید' : 'تأیید ایمیل'}
            </button>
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
      </section>
    </main>
  )
}

export default EmailConfirmationPage