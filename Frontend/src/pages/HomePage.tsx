import './HomePage.css'
const sampleEvents = [
  {
    category: 'جشن',
    title: 'جشن دانشجویی بهار',
    date: '۳۰ اردیبهشت ۱۴۰۵',
    location: 'سالن مرکزی',
    image:
      'https://images.unsplash.com/photo-1506157786151-b8491531f063?w=800',
  },
  {
    category: 'همایش',
    title: 'همایش نوآوری و فناوری',
    date: '۲۸ اردیبهشت ۱۴۰۵',
    location: 'سالن همایش‌ها',
    image:
      'https://images.unsplash.com/photo-1540575467063-178a50c2df87?w=800',
  },
  {
    category: 'کارگاه',
    title: 'کارگاه برنامه‌نویسی وب',
    date: '۲۵ اردیبهشت ۱۴۰۵',
    location: 'سالن فناوری',
    image:
      'https://images.unsplash.com/photo-1519389950473-47ba0277781c?w=800',
  },
]

function HomePage() {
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

        <nav className="main-nav">
          <a className="active" href="#home">خانه</a>
          <a href="#events">رویدادها</a>
          <a href="#about">درباره ما</a>
          <a href="#contact">تماس با ما</a>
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

          <div className="events-grid">
            {sampleEvents.map((event) => (
              <article className="event-card" key={event.title}>
                <div className="event-image">
                  <img src={event.image} alt={event.title} />
                  <span className="event-category">{event.category}</span>
                </div>
                <div className="event-info">
                  <h3>{event.title}</h3>
                  <p><span>▦</span>{event.date}</p>
                  <p><span>⌖</span>{event.location}</p>
                  <a href="/events">جزئیات بیشتر ←</a>
                </div>
              </article>
            ))}
          </div>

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
