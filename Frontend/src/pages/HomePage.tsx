import { useEffect, useState } from 'react'
import './HomePage.css'
import { getApiBaseUrl } from '../services/api'

interface HomeEvent {
  id: string
  title: string
  category: number | string
  startsAt: string
  location: string
  coverImageKey: string | null
}

const categoryNames: Record<string, string> = {
  Workshop: 'کارگاه',
  Seminar: 'همایش',
  Competition: 'مسابقه',
  ScientificVisit: 'بازدید علمی',
  Other: 'سایر',
  '0': 'کارگاه',
  '1': 'همایش',
  '2': 'مسابقه',
  '3': 'بازدید علمی',
  '4': 'سایر',
}

function HomePage() {
  const [events, setEvents] = useState<HomeEvent[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [menuOpen, setMenuOpen] = useState(false)

  useEffect(() => {
    async function loadEvents() {
      try {
        const response = await fetch(`${getApiBaseUrl()}/api/events`)

        if (!response.ok) {
          throw new Error('دریافت رویدادها ناموفق بود.')
        }

        const data: HomeEvent[] = await response.json()
        setEvents(data)
      } catch {
        setError('دریافت رویدادها با مشکل مواجه شد.')
      } finally {
        setLoading(false)
      }
    }

    void loadEvents()
  }, [])
  return (
    <div className="home-page" dir="rtl">

      <header className="site-header">
        <a className="brand" href="#home">
          <img
            className="brand-logo"
            src="/university-of-kurdistan-logo.png"
            alt="لوگوی دانشگاه کردستان"
          />
          <span>Campus.Events</span>
        </a>

        <button
          className="menu-toggle"
          type="button"
          aria-label="باز و بسته کردن منو"
          aria-expanded={menuOpen}
          onClick={() => setMenuOpen(!menuOpen)}
        >
          <span />
          <span />
          <span />
        </button>

        <nav className={`main-nav ${menuOpen ? 'menu-open' : ''}`}>
          <a className="active" href="#home" onClick={() => setMenuOpen(false)}>خانه</a>
          <a href="#events" onClick={() => setMenuOpen(false)}>رویدادها</a>
          <a href="#about" onClick={() => setMenuOpen(false)}>درباره ما</a>
          <a href="#contact" onClick={() => setMenuOpen(false)}>تماس با ما</a>
        </nav>

        <a className="login-button" href="/login">ورود / ثبت‌نام</a>
      </header>


      <main>
        <section className="hero-section" id="home">
          <div className="hero-content">
            <span className="hero-eyebrow">سامانه جامع رویدادهای دانشگاه کردستان</span>
            <h1>
              رویدادهای دانشگاهی
              <br />
              در یک نگاه
            </h1>
            <p>
              از همایش‌ها و کارگاه‌ها تا جشن‌ها و برنامه‌های دانشجویی؛
              همه‌چیز در Campus.Events
            </p>
            <a className="gold-button" href="#events">
              مشاهده رویدادها <span>←</span>
            </a>
          </div>

          <div className="hero-image">
            <img
              src="/university-campus.jpg"
              alt="سردر اصلی دانشگاه کردستان"
            />
          </div>
          <div className="hero-decoration" />
        </section>

        <section className="events-section" id="events">
          <div className="section-heading">
            <span>فرصت‌های پیش رو</span>
            <h2>رویدادهای پیش رو</h2>
            <div className="heading-line" />
          </div>
          {loading && <p>در حال دریافت رویدادها...</p>}

          {error && <p>{error}</p>}

          {!loading && !error && events.length === 0 && (
            <p>در حال حاضر رویدادی برای نمایش وجود ندارد.</p>
          )}

          {!loading && !error && (
            <div className="events-grid">
              {events.map((event) => (
                <article className="event-card" key={event.id}>
                  <div className="event-image">
                    <img
                      src={
                        event.coverImageKey
                          ? `${getApiBaseUrl()}/uploads/events/${encodeURIComponent(event.coverImageKey)}`
                          : '/university-campus.jpg'
                      }
                      alt={event.title}
                    />

                    <span className="event-category">
                      {categoryNames[String(event.category)] ?? 'رویداد'}
                    </span>
                  </div>

                  <div className="event-info">
                    <h3>{event.title}</h3>

                    <p>
                      <span>▦</span>
                      {new Intl.DateTimeFormat('fa-IR', {
                        year: 'numeric',
                        month: 'long',
                        day: 'numeric',
                      }).format(new Date(event.startsAt))}
                    </p>

                    <p><span>⌖</span>{event.location}</p>

                    <a
                      className="home-event-details-button"
                      href={`/events/${event.id}`}
                    >
                      مشاهده جزئیات
                    </a>
                  </div>
                </article>
              ))}
            </div>
          )}

          <div className="all-events">
            <a href="/events">مشاهده همه رویدادها ←</a>
          </div>
        </section>

        <section className="features-section" id="about">
          <div className="feature-item">
            <span>▦</span>
            <p>مدیریت آسان رویدادها</p>
          </div>
          <div className="feature-item">
            <span>♧</span>
            <p>ارتباط با جامعه دانشگاهی</p>
          </div>
          <div className="feature-item">
            <span>♧</span>
            <p>اطلاع‌رسانی سریع رویدادها</p>
          </div>
        </section>
      </main>

      <footer className="site-footer" id="contact">
        <a className="footer-brand" href="#home">🎓 Campus.Events</a>
        <p>همراه شما برای تجربه رویدادهای بهتر</p>
        <span>ساخته‌شده برای جامعه دانشگاهی کردستان ♥</span>
      </footer>
    </div>
  )
}

export default HomePage
