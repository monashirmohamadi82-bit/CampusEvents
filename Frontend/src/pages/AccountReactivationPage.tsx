import './AccountPages.css'
import { useEffect, useState, type FormEvent } from 'react'
import { getApiBaseUrl } from '../services/api'

function AccountReactivationPage() {
  const [requestEmail, setRequestEmail] = useState('')
  const [status, setStatus] = useState<
    'ready' | 'loading' | 'sent' | 'confirmed' | 'failed'
  >('ready')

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
    const apiBaseUrl = getApiBaseUrl()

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
    const apiBaseUrl = getApiBaseUrl()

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
    <main className="account-page" dir="rtl">
      <section className="account-card">
        <div className="account-logo">🎓</div>
        <h1>فعال‌سازی دوباره حساب</h1>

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
            <button className="primary-button" type="submit">
              دریافت پیوند فعال‌سازی
            </button>
          </form>
        )}

        {hasToken && status === 'ready' && (
          <>
            <p>برای فعال‌سازی دوباره حساب خود، پیوند ارسال‌شده به ایمیلتان را تأیید کنید.</p>
            <button className="primary-button" onClick={confirmReactivation}>
              فعال‌سازی دوباره حساب
            </button>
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
      </section>
    </main>
  )
}

export default AccountReactivationPage