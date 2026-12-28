
import { useEffect, useState } from 'react'
import { studentApi } from '../services/studentApi'
import type { FormEvent } from 'react'
import type {
    StudentProfile,
    EventItem,
    StudentRegistration,
} from '../services/studentApi'
import './StudentDashboard.css'
import { getApiBaseUrl } from '../services/api'
const API_URL = getApiBaseUrl()

type Tab = 'overview' | 'events' | 'registrations' | 'profile'

function StudentDashboard() {
    const [activeTab, setActiveTab] = useState<Tab>(() => {
        const params = new URLSearchParams(window.location.search)
        return params.get('tab') === 'registrations' ? 'registrations' : 'overview'
    })
    const [profile, setProfile] = useState<StudentProfile | null>(null)
    const [events, setEvents] = useState<EventItem[]>([])
    const [registrations, setRegistrations] = useState<StudentRegistration[]>([])
    const [loading, setLoading] = useState(true)
    const [error, setError] = useState('')
    const [search, setSearch] = useState('')
    const [category, setCategory] = useState('')
    const [isEditingProfile, setIsEditingProfile] = useState(false)
    const [savingProfile, setSavingProfile] = useState(false)
    const [mobileMenuOpen, setMobileMenuOpen] = useState(false)
    const [profileForm, setProfileForm] = useState({
        firstName: '',
        lastName: '',
        email: '',
        studentNumber: '',
        fieldOfStudy: '',
        studyLevel: '',
        specialization: '',
    })

    async function loadDashboard() {
        setLoading(true)
        setError('')

        try {
            const [profileData, eventData, registrationData] = await Promise.all([
                studentApi.getProfile(),
                studentApi.getEvents(),
                studentApi.getMyRegistrations(),
            ])

            setProfile(profileData)
            setEvents(eventData)
            setRegistrations(registrationData)
        } catch (err) {
            setError(err instanceof Error ? err.message : 'خطا در دریافت اطلاعات')
        } finally {
            setLoading(false)
        }
    }

    useEffect(() => {
        void loadDashboard()
    }, [])

    async function searchEvents() {
        try {
            setLoading(true)
            setEvents(await studentApi.getEvents(search, category))
        } catch (err) {
            setError(err instanceof Error ? err.message : 'خطا در جست‌وجو')
        } finally {
            setLoading(false)
        }
    }

    async function register(eventId: string) {
        if (!window.confirm('آیا برای این رویداد ثبت‌نام می‌کنید؟')) return

        try {
            await studentApi.register(eventId)
            alert('درخواست ثبت‌نام با موفقیت انجام شد.')
            await loadDashboard()
        } catch (err) {
            alert(err instanceof Error ? err.message : 'ثبت‌نام انجام نشد')
        }
    }

    async function cancelRegistration(eventId: string) {
        if (!window.confirm('از لغو ثبت‌نام مطمئن هستید؟')) return

        try {
            await studentApi.cancelRegistration(eventId)
            alert('ثبت‌نام لغو شد.')
            await loadDashboard()
        } catch (err) {
            alert(err instanceof Error ? err.message : 'لغو ثبت‌نام انجام نشد')
        }
    }

    async function logout() {
        try {
            await studentApi.logout()
        } catch {
            // حتی در صورت خطای سرور، نشست محلی پاک می‌شود.
        }

        sessionStorage.removeItem('accessToken')
        window.location.href = '/login'
    }

    const confirmedCount = registrations.filter(
        item => item.registrationStatus === 'Confirmed' ||
            item.registrationStatus === 0,
    ).length

    const waitlistedCount = registrations.filter(
        item => item.registrationStatus === 'Waitlisted' ||
            item.registrationStatus === 1,
    ).length

    const activeRegistrations = registrations.filter(
        item => !item.isEventCancelled &&
            item.registrationStatus !== 'Cancelled' &&
            item.registrationStatus !== 2,
    )

    const formatDate = (value: string) =>
        new Intl.DateTimeFormat('fa-IR', {
            dateStyle: 'medium',
            timeStyle: 'short',
        }).format(new Date(value))

    const categoryName = (value: string | number) => {
        const categories: Record<string, string> = {
            Workshop: 'کارگاه',
            Seminar: 'سمینار',
            Competition: 'مسابقه',
            ScientificVisit: 'بازدید علمی',
            Other: 'سایر',
            '0': 'کارگاه',
            '1': 'سمینار',
            '2': 'مسابقه',
            '3': 'بازدید علمی',
            '4': 'سایر',
        }
        return categories[String(value)] || 'سایر'
    }

    const statusName = (value: string | number) => {
        const statuses: Record<string, string> = {
            Confirmed: 'ثبت‌نام قطعی',
            Waitlisted: 'در فهرست انتظار',
            Cancelled: 'لغوشده',
            '0': 'ثبت‌نام قطعی',
            '1': 'در فهرست انتظار',
            '2': 'لغوشده',
        }
        return statuses[String(value)] || 'نامشخص'
    }

    function renderEvents() {
        if (!events.length) {
            return <div className="student-empty">رویدادی برای نمایش وجود ندارد.</div>
        }

        return (
            <div className="student-event-grid">
                {events.map(event => (
                    <article
                        className="student-event-card"
                        key={event.id}
                        onClick={() => window.location.href = `/events/${event.id}`}
                        style={{ cursor: 'pointer' }}
                    >
                        {event.coverImageKey && (
                            <img
                                src={`${API_URL}/uploads/events/${encodeURIComponent(event.coverImageKey)}`}
                                alt={`تصویر ${event.title}`}
                                className="student-event-image"
                            />
                        )}

                        <div className="event-category">{categoryName(event.category)}</div>
                        <h3>{event.title}</h3>
                        <p>{event.description}</p>
                        <div className="event-meta">📅 {formatDate(event.startsAt)}</div>
                        <div className="event-meta">📍 {event.location}</div>
                        <div className="event-meta">
                            ظرفیت باقی‌مانده: {event.remainingCapacity ?? event.capacity - event.confirmedRegistrationCount}
                        </div>
                        <button
                            onClick={(e) => {
                                e.stopPropagation()
                                void register(event.id)
                            }}
                        >
                            ثبت‌نام در رویداد
                        </button>
                    </article>
                ))}
            </div>
        )
    }

    function renderRegistrations() {
        if (!registrations.length) {
            return <div className="student-empty">هنوز در رویدادی ثبت‌نام نکرده‌اید.</div>
        }

        return (
            <div className="student-table-wrap">
                <table className="student-table">
                    <thead>
                        <tr>
                            <th>عنوان رویداد</th>
                            <th>تاریخ</th>
                            <th>محل برگزاری</th>
                            <th>وضعیت</th>
                            <th>عملیات</th>
                        </tr>
                    </thead>
                    <tbody>
                        {registrations.map(item => (
                            <tr key={`${item.eventId}-${item.registeredAt}`}>
                                <td>{item.title}</td>
                                <td>{formatDate(item.startsAt)}</td>
                                <td>{item.location}</td>
                                <td>
                                    <span className={`registration-status status-${String(item.registrationStatus).toLowerCase()}`}>
                                        {item.isEventCancelled
                                            ? 'رویداد لغو شده'
                                            : statusName(item.registrationStatus)}
                                    </span>
                                    {item.waitlistPosition && (
                                        <small>رتبه انتظار: {item.waitlistPosition}</small>
                                    )}
                                </td>
                                <td>
                                    {!item.isEventCancelled &&
                                        item.registrationStatus !== 'Cancelled' &&
                                        item.registrationStatus !== 2 && (
                                            <button
                                                className="cancel-button"
                                                onClick={() => void cancelRegistration(item.eventId)}
                                            >
                                                لغو ثبت‌نام
                                            </button>
                                        )}
                                </td>
                            </tr>
                        ))}
                    </tbody>
                </table>
            </div>
        )
    }

    function startProfileEditing() {
        if (!profile) return

        setProfileForm({
            firstName: profile.firstName || '',
            lastName: profile.lastName || '',
            email: profile.email || '',
            studentNumber: profile.studentNumber || '',
            fieldOfStudy: profile.fieldOfStudy || '',
            studyLevel: profile.studyLevel == null ? '' : String(profile.studyLevel),
            specialization: profile.specialization || '',
        })

        setIsEditingProfile(true)
    }

    async function saveProfile(event: FormEvent<HTMLFormElement>) {
        event.preventDefault()
        setSavingProfile(true)
        setError('')

        try {
            const result = await studentApi.updateProfile({
                firstName: profileForm.firstName.trim(),
                lastName: profileForm.lastName.trim(),
                email: profileForm.email.trim() || null,
                studentNumber: profileForm.studentNumber.trim() || null,
                fieldOfStudy: profileForm.fieldOfStudy.trim() || null,
                studyLevel: profileForm.studyLevel === ''
                    ? null
                    : Number(profileForm.studyLevel),
                specialization: profileForm.specialization.trim() || null,
            })

            setProfile(result.profile)
            setIsEditingProfile(false)

            if (result.pendingEmail) {
                alert('اطلاعات ذخیره شد. برای تأیید ایمیل جدید، صندوق ورودی خود را بررسی کنید.')
            } else {
                alert('پروفایل با موفقیت ویرایش شد.')
            }

            await loadDashboard()
        } catch (err) {
            setError(err instanceof Error ? err.message : 'ویرایش پروفایل انجام نشد.')
        } finally {
            setSavingProfile(false)
        }
    }

    function renderProfile() {
        if (!profile) return null

        if (isEditingProfile) {
            return (
                <form className="student-profile-card" onSubmit={saveProfile}>
                    <h2>ویرایش اطلاعات شخصی</h2>

                    <div className="profile-edit-grid">
                        <label>
                            نام
                            <input
                                required
                                maxLength={100}
                                value={profileForm.firstName}
                                onChange={e => setProfileForm({ ...profileForm, firstName: e.target.value })}
                            />
                        </label>

                        <label>
                            نام خانوادگی
                            <input
                                required
                                maxLength={100}
                                value={profileForm.lastName}
                                onChange={e => setProfileForm({ ...profileForm, lastName: e.target.value })}
                            />
                        </label>

                        <label>
                            ایمیل
                            <input
                                type="email"
                                value={profileForm.email}
                                onChange={e => setProfileForm({ ...profileForm, email: e.target.value })}
                            />
                        </label>

                        <label>
                            شماره دانشجویی
                            <input
                                maxLength={64}
                                value={profileForm.studentNumber}
                                onChange={e => setProfileForm({ ...profileForm, studentNumber: e.target.value })}
                            />
                        </label>

                        <label>
                            رشته تحصیلی
                            <input
                                maxLength={150}
                                value={profileForm.fieldOfStudy}
                                onChange={e => setProfileForm({ ...profileForm, fieldOfStudy: e.target.value })}
                            />
                        </label>

                        <label>
                            مقطع تحصیلی
                            <select
                                value={profileForm.studyLevel}
                                onChange={e => setProfileForm({ ...profileForm, studyLevel: e.target.value })}
                            >
                                <option value="">انتخاب کنید</option>
                                <option value="0">کاردانی</option>
                                <option value="1">کارشناسی</option>
                                <option value="2">کارشناسی ارشد</option>
                                <option value="3">دکتری</option>
                            </select>
                        </label>

                        <label>
                            گرایش
                            <input
                                maxLength={150}
                                value={profileForm.specialization}
                                onChange={e => setProfileForm({ ...profileForm, specialization: e.target.value })}
                            />
                        </label>
                    </div>

                    <div className="profile-actions">
                        <button type="submit" disabled={savingProfile}>
                            {savingProfile ? 'در حال ذخیره...' : 'ذخیره تغییرات'}
                        </button>

                        <button
                            type="button"
                            className="profile-cancel"
                            onClick={() => setIsEditingProfile(false)}
                        >
                            انصراف
                        </button>
                    </div>
                </form>
            )
        }

        return (
            <div className="student-profile-card">
                <div className="profile-heading">
                    <h2>اطلاعات حساب کاربری</h2>
                    <button onClick={startProfileEditing}>ویرایش پروفایل</button>
                </div>

                <div className="profile-grid">
                    <div><label>نام</label><strong>{profile.firstName}</strong></div>
                    <div><label>نام خانوادگی</label><strong>{profile.lastName}</strong></div>
                    <div><label>ایمیل</label><strong>{profile.email}</strong></div>
                    <div><label>شماره دانشجویی</label><strong>{profile.studentNumber || 'ثبت نشده'}</strong></div>
                    <div><label>رشته تحصیلی</label><strong>{profile.fieldOfStudy || 'ثبت نشده'}</strong></div>
                    <div><label>گرایش</label><strong>{profile.specialization || 'ثبت نشده'}</strong></div>
                </div>
            </div>
        )
    }

    if (loading && !profile) {
        return <div className="student-loading">در حال دریافت اطلاعات...</div>
    }

    return (
        <div className="student-dashboard" dir="rtl">

            <aside className={`student-sidebar ${mobileMenuOpen ? 'mobile-open' : ''}`}>
                <div className="student-brand">
                    <span>CE</span>
                    <div>
                        <strong>Campus Events</strong>
                        <small>پنل دانشجو</small>
                    </div>
                </div>

                <div className="student-user">
                    <div className="student-avatar">
                        {profile?.firstName?.charAt(0)}
                    </div>
                    <div>
                        <strong>{profile?.firstName} {profile?.lastName}</strong>
                        <small>دانشجو</small>
                    </div>
                </div>

                <nav className="student-nav">
                    <button className={activeTab === 'overview' ? 'active' : ''} onClick={() => { setActiveTab('overview'); setMobileMenuOpen(false) }}>داشبورد</button>
                    <button className={activeTab === 'events' ? 'active' : ''} onClick={() => { setActiveTab('events'); setMobileMenuOpen(false) }}>رویدادها</button>
                    <button className={activeTab === 'registrations' ? 'active' : ''} onClick={() => { setActiveTab('registrations'); setMobileMenuOpen(false) }}>رویدادهای من</button>
                    <button className={activeTab === 'profile' ? 'active' : ''} onClick={() => { setActiveTab('profile'); setMobileMenuOpen(false) }}>پروفایل من</button>
                </nav>

                <button className="student-logout" onClick={() => void logout()}>
                    خروج از حساب
                </button>
            </aside>


            <main className="student-main">
                <button
                    className="student-mobile-toggle"
                    onClick={() => setMobileMenuOpen(!mobileMenuOpen)}
                    aria-label="باز کردن منو"
                    aria-expanded={mobileMenuOpen}
                >
                    ☰
                </button>
                <header className="student-header">
                    <div>
                        <h1>
                            {activeTab === 'overview' && 'داشبورد دانشجو'}
                            {activeTab === 'events' && 'رویدادهای دانشگاه'}
                            {activeTab === 'registrations' && 'رویدادهای من'}
                            {activeTab === 'profile' && 'پروفایل من'}
                        </h1>
                        <p>به سامانه مدیریت رویدادهای دانشگاه خوش آمدید.</p>
                    </div>
                </header>

                {error && <div className="student-error">{error}</div>}

                {activeTab === 'overview' && (
                    <>
                        <section className="student-welcome">
                            <h2>سلام {profile?.firstName} عزیز 👋</h2>
                            <p>رویدادهای مورد علاقه‌ات را پیدا کن و در آن‌ها شرکت کن.</p>
                        </section>

                        <section className="student-stats">
                            <article><span>کل ثبت‌نام‌ها</span><strong>{registrations.length}</strong></article>
                            <article><span>ثبت‌نام قطعی</span><strong>{confirmedCount}</strong></article>
                            <article><span>فهرست انتظار</span><strong>{waitlistedCount}</strong></article>
                            <article><span>رویدادهای فعال</span><strong>{activeRegistrations.length}</strong></article>
                        </section>

                        <section className="student-section">
                            <div className="section-heading">
                                <h2>رویدادهای پیش‌رو</h2>
                                <button onClick={() => setActiveTab('events')}>مشاهده همه</button>
                            </div>
                            {renderEvents()}
                        </section>
                    </>
                )}

                {activeTab === 'events' && (
                    <section className="student-section">
                        <div className="student-search">
                            <input
                                value={search}
                                onChange={event => setSearch(event.target.value)}
                                placeholder="جست‌وجوی عنوان رویداد..."
                            />
                            <select value={category} onChange={event => setCategory(event.target.value)}>
                                <option value="">همه دسته‌بندی‌ها</option>
                                <option value="Workshop">کارگاه</option>
                                <option value="Seminar">سمینار</option>
                                <option value="Competition">مسابقه</option>
                                <option value="ScientificVisit">بازدید علمی</option>
                                <option value="Other">سایر</option>
                            </select>
                            <button onClick={() => void searchEvents()}>جست‌وجو</button>
                        </div>
                        {renderEvents()}
                    </section>
                )}

                {activeTab === 'registrations' && (
                    <section className="student-section">
                        {renderRegistrations()}
                    </section>
                )}

                {activeTab === 'profile' && (
                    <section className="student-section">
                        {renderProfile()}
                    </section>
                )}
            </main>
        </div>
    )
}

export default StudentDashboard
