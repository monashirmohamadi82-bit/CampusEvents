
import { useEffect, useState, type FormEvent } from 'react'
import adminApi, {
    type User,
    type UserRole,
    type UserDetails,
    type CreateOrganizerRequest,
} from '../services/adminApi'
import eventAdminApi, {
    type ManagedEvent,
    type EventDetails,
    type EventParticipants,
    type EventCategory,
    type EventRequest,
} from '../services/eventAdminApi'
import './AdminDashboard.css'
import DatePickerImport, { DateObject } from 'react-multi-date-picker'
import TimePickerImport from 'react-multi-date-picker/plugins/time_picker'
import persian from 'react-date-object/calendars/persian'
import persian_fa from 'react-date-object/locales/persian_fa'
function unwrap<T>(mod: T): T {
    return (mod as unknown as { default?: T }).default ?? mod
}

const DatePicker = unwrap(DatePickerImport)
const TimePicker = unwrap(TimePickerImport)

type Tab = 'overview' | 'users' | 'events' | 'create-organizer'

function roleLabel(role: UserRole) {
    if (role === 1 || role === 'Student') return 'دانشجو'
    if (role === 2 || role === 'Organizer') return 'برگزارکننده'
    if (role === 3 || role === 'Admin') return 'مدیر سامانه'
    return 'نامشخص'
}

function isActive(status: UserDetails['accountStatus']) {
    return status === 'Active' || status === 1
}

function AdminDashboard() {
    const [tab, setTab] = useState<Tab>('overview')
    const [mobileMenuOpen, setMobileMenuOpen] = useState(false)
    const [users, setUsers] = useState<User[]>([])
    const [search, setSearch] = useState('')
    const [loading, setLoading] = useState(true)
    const [busyUser, setBusyUser] = useState('')
    const [error, setError] = useState('')
    const [success, setSuccess] = useState('')
    const userName = sessionStorage.getItem('userName') || 'مدیر سامانه'

    const [events, setEvents] = useState<ManagedEvent[]>([])
    const [eventSearch, setEventSearch] = useState('')
    const [loadingEvents, setLoadingEvents] = useState(false)
    const [busyEvent, setBusyEvent] = useState('')
    const [selectedEvent, setSelectedEvent] = useState<EventDetails | null>(null)
    const [participants, setParticipants] = useState<EventParticipants | null>(null)
    const [eventFormOpen, setEventFormOpen] = useState(false)
    const [editingEvent, setEditingEvent] = useState<EventDetails | null>(null)
    const [selectedOrganizerId, setSelectedOrganizerId] = useState('')


    const [eventForm, setEventForm] = useState<EventRequest>({
        title: '',
        description: '',
        category: 'Workshop',
        startsAt: '',
        endsAt: '',
        location: '',
        capacity: 30,
        coverImageKey: null,
    })
    const [form, setForm] = useState<CreateOrganizerRequest>({
        firstName: '',
        lastName: '',
        email: '',
        initialPassword: '',
    })

    async function loadUsers() {
        setLoading(true)
        setError('')
        try {
            setUsers(await adminApi.getUsers())
        } catch (e) {
            setError(e instanceof Error ? e.message : 'دریافت کاربران ناموفق بود.')
        } finally {
            setLoading(false)
        }
    }

    async function loadEvents() {
        setLoadingEvents(true)
        setError('')

        try {
            setEvents(await eventAdminApi.getEvents())
        } catch (e) {
            setError(e instanceof Error ? e.message : 'دریافت رویدادها ناموفق بود.')
        } finally {
            setLoadingEvents(false)
        }
    }

    async function viewEvent(eventId: string) {
        setBusyEvent(eventId)
        setError('')
        setParticipants(null)

        try {
            const details = await eventAdminApi.getEvent(eventId)
            setSelectedEvent(details)

            const people = await eventAdminApi.getParticipants(eventId)
            setParticipants(people)
        } catch (e) {
            setError(e instanceof Error ? e.message : 'دریافت جزئیات رویداد ناموفق بود.')
        } finally {
            setBusyEvent('')
        }
    }


    function startEditEvent() {
        if (!selectedEvent) return

        setEditingEvent(selectedEvent)

        setEventForm({
            title: selectedEvent.title,
            description: selectedEvent.description,
            category: selectedEvent.category,
            startsAt: selectedEvent.startsAt,
            endsAt: selectedEvent.endsAt,
            location: selectedEvent.location,
            capacity: selectedEvent.capacity,
            coverImageKey: selectedEvent.coverImageKey,
        })

        setSelectedEvent(null)
        setParticipants(null)
        setEventFormOpen(true)
    }
    async function saveEvent(event: FormEvent<HTMLFormElement>) {
        event.preventDefault()
        if (!eventForm.startsAt || !eventForm.endsAt) {
            setError('تاریخ شروع و پایان را انتخاب کنید.')
            return
        }

        if (new Date(eventForm.endsAt) <= new Date(eventForm.startsAt)) {
            setError('زمان پایان باید بعد از زمان شروع باشد.')
            return
        }
        setBusyEvent('save')
        setError('')
        setSuccess('')

        try {
            const payload: EventRequest = {
                ...eventForm,
                startsAt: new Date(eventForm.startsAt).toISOString(),
                endsAt: new Date(eventForm.endsAt).toISOString(),
            }

            if (editingEvent) {
                await eventAdminApi.updateEvent(editingEvent.id, {
                    ...payload,
                    rowVersion: editingEvent.rowVersion,
                })
                setSuccess('رویداد با موفقیت ویرایش شد.')
            } else {
                await eventAdminApi.createEvent(payload)
                setSuccess('رویداد با موفقیت ایجاد شد.')
            }

            setEventFormOpen(false)
            setEditingEvent(null)
            setSelectedEvent(null)

            setEventForm({
                title: '',
                description: '',
                category: 'Workshop',
                startsAt: '',
                endsAt: '',
                location: '',
                capacity: 30,
                coverImageKey: null,
            })

            await loadEvents()
        } catch (e) {
            setError(e instanceof Error ? e.message : 'ذخیره رویداد ناموفق بود.')
        } finally {
            setBusyEvent('')
        }
    }

    useEffect(() => {
        void loadUsers()
    }, [])
    const filteredUsers = users.filter(user => {
        const query = search.trim().toLowerCase()

        return (
            user.email.toLowerCase().includes(query) ||
            `${user.firstName} ${user.lastName}`.toLowerCase().includes(query) ||
            (user.studentNumber || '').toLowerCase().includes(query) ||
            roleLabel(user.role).toLowerCase().includes(query)
        )
    })
    async function promoteUser(user: User) {
        if (!window.confirm(`نقش ${user.email} به برگزارکننده تغییر کند؟`)) return

        setBusyUser(user.id)
        setError('')
        setSuccess('')

        try {
            await adminApi.changeUserRole(user.id, { role: 2 })
            setSuccess('نقش کاربر با موفقیت به برگزارکننده تغییر کرد.')
            await loadUsers()
        } catch (e) {
            setError(e instanceof Error ? e.message : 'تغییر نقش ناموفق بود.')
        } finally {
            setBusyUser('')
        }
    }

    async function toggleUserStatus(user: User) {
        setBusyUser(user.id)
        setError('')
        setSuccess('')

        try {
            const details = await adminApi.getUser(user.id)
            const active = isActive(details.accountStatus)

            if (!window.confirm(
                active
                    ? `حساب ${user.email} غیرفعال شود؟`
                    : `حساب ${user.email} فعال شود؟`,
            )) return

            await adminApi.setUserStatus(user.id, { isActive: !active })
            setSuccess(active ? 'حساب کاربر غیرفعال شد.' : 'حساب کاربر فعال شد.')
            await loadUsers()
        } catch (e) {
            setError(e instanceof Error ? e.message : 'تغییر وضعیت حساب ناموفق بود.')
        } finally {
            setBusyUser('')
        }
    }

    async function createOrganizer(event: FormEvent<HTMLFormElement>) {
        event.preventDefault()
        setBusyUser('create')
        setError('')
        setSuccess('')

        try {
            await adminApi.createOrganizer(form)
            setForm({
                firstName: '',
                lastName: '',
                email: '',
                initialPassword: '',
            })
            setSuccess('حساب برگزارکننده ایجاد شد.')
            await loadUsers()
            setTab('users')
        } catch (e) {
            setError(e instanceof Error ? e.message : 'ایجاد حساب ناموفق بود.')
        } finally {
            setBusyUser('')
        }
    }

    function logout() {
        sessionStorage.removeItem('accessToken')
        sessionStorage.removeItem('userRole')
        window.location.href = '/login'
    }

    const students = users.filter(u => u.role === 1 || u.role === 'Student').length
    const organizers = users.filter(u => u.role === 2 || u.role === 'Organizer').length
    const admins = users.filter(u => u.role === 3 || u.role === 'Admin').length
    const filteredEvents = events.filter(event =>
        event.title.toLowerCase().includes(eventSearch.trim().toLowerCase()) ||
        event.location.toLowerCase().includes(eventSearch.trim().toLowerCase())
    )

    function categoryLabel(category: EventCategory) {
        const value = typeof category === 'string'
            ? category
            : ['Workshop', 'Seminar', 'Competition', 'ScientificVisit', 'Other'][category]

        const labels: Record<string, string> = {
            Workshop: 'کارگاه',
            Seminar: 'سمینار',
            Competition: 'مسابقه',
            ScientificVisit: 'بازدید علمی',
            Other: 'سایر',
        }

        return labels[value] || 'نامشخص'
    }

    return (
        <div className="admin-layout" dir="rtl">
            <aside className={`admin-sidebar ${mobileMenuOpen ? 'mobile-open' : ''}`}>
                <div className="admin-brand">
                    <span className="admin-brand-icon">C</span>
                    <div>
                        <strong>Campus Events</strong>
                        <small>پنل مدیریت سامانه</small>
                    </div>
                </div>

                <div className="admin-user">
                    <div className="admin-avatar">A</div>
                    <div>
                        <strong>{userName}</strong>
                        <small>Administrator</small>
                    </div>
                </div>

                <nav className="admin-nav">
                    <button
                        className={tab === 'overview' ? 'active' : ''}
                        onClick={() => {
                            setTab('overview')
                            setMobileMenuOpen(false)
                        }}
                    >
                        نمای کلی
                    </button>

                    <button
                        className={tab === 'users' ? 'active' : ''}
                        onClick={() => {
                            setTab('users')
                            setMobileMenuOpen(false)
                        }}
                    >
                        مدیریت کاربران
                    </button>

                    <button
                        className={tab === 'events' ? 'active' : ''}
                        onClick={() => {
                            setTab('events')
                            void loadEvents()
                            setSelectedEvent(null)
                            setParticipants(null)
                            setMobileMenuOpen(false)
                        }}
                    >
                        مدیریت رویدادها
                    </button>

                    <button
                        className={tab === 'create-organizer' ? 'active' : ''}
                        onClick={() => {
                            setTab('create-organizer')
                            setMobileMenuOpen(false)
                        }}
                    >
                        ایجاد برگزارکننده
                    </button>
                </nav>

                <button className="admin-logout" onClick={logout}>
                    خروج از حساب
                </button>
            </aside>

            <main className="admin-main">
                <button
                    type="button"
                    className="admin-mobile-toggle"
                    onClick={() => setMobileMenuOpen(!mobileMenuOpen)}
                    aria-label="باز کردن منو"
                    aria-expanded={mobileMenuOpen}
                >
                    ☰
                </button>
                <header className="admin-header">
                    <div>
                        <h1>داشبورد مدیریت</h1>
                        <p>مدیریت کاربران و دسترسی‌های سامانه</p>
                    </div>
                    <span className="admin-header-badge">مدیر سامانه</span>
                </header>

                {error && <div className="admin-message error">{error}</div>}
                {success && <div className="admin-message success">{success}</div>}

                {tab === 'overview' && (
                    <>
                        <section className="admin-welcome">
                            <h2>خوش آمدید، {userName}</h2>
                            <p>از این بخش می‌توانید کاربران و نقش‌های سامانه را مدیریت کنید.</p>
                        </section>

                        <section className="admin-stats">
                            <article><span>کل کاربران</span><strong>{loading ? '...' : users.length}</strong></article>
                            <article><span>دانشجویان</span><strong>{students}</strong></article>
                            <article><span>برگزارکنندگان</span><strong>{organizers}</strong></article>
                            <article><span>مدیران</span><strong>{admins}</strong></article>
                        </section>

                        <section className="admin-section">
                            <div className="admin-section-heading">
                                <h2>مدیریت سامانه</h2>
                                <button className="admin-primary-button" onClick={() => setTab('users')}>
                                    مشاهده کاربران
                                </button>
                            </div>
                            <p>می‌توانید نقش کاربران را تغییر دهید و وضعیت حساب آن‌ها را مدیریت کنید.</p>
                        </section>
                    </>
                )}

                {tab === 'users' && (
                    <section className="admin-section">
                        <div className="admin-section-heading">
                            <div>
                                <h2>مدیریت کاربران</h2>
                                <p>مشاهده کاربران و مدیریت نقش و وضعیت حساب</p>
                            </div>
                            <button className="admin-primary-button" onClick={() => setTab('create-organizer')}>
                                ایجاد برگزارکننده
                            </button>
                        </div>

                        <input
                            className="admin-search"
                            placeholder="جستجو بر اساس ایمیل یا نقش..."
                            value={search}
                            onChange={e => setSearch(e.target.value)}
                        />

                        {loading ? <p className="admin-empty">در حال دریافت اطلاعات...</p> :
                            <div className="admin-table-wrapper">
                                <table className="admin-table">
                                    <thead>
                                        <tr>
                                            <th>نام و نام خانوادگی</th>
                                            <th>ایمیل</th>
                                            <th>نقش فعلی</th>
                                            <th>شماره دانشجویی</th>
                                            <th>رشته تحصیلی</th>
                                            <th>مقطع تحصیلی</th>
                                            <th>تخصص</th>
                                            <th>تأیید ایمیل</th>
                                            <th>وضعیت حساب</th>
                                            <th>مدیریت نقش</th>
                                        </tr>
                                    </thead>
                                    <tbody>
                                        {filteredUsers.map(user => (
                                            <tr key={user.id}>
                                                <td>{`${user.firstName} ${user.lastName}`.trim()}</td>

                                                <td>{user.email}</td>

                                                <td>
                                                    <span className="admin-role">
                                                        {roleLabel(user.role)}
                                                    </span>
                                                </td>

                                                <td>
                                                    {user.role === 1 || user.role === 'Student'
                                                        ? user.studentNumber || '—'
                                                        : '—'}
                                                </td>

                                                <td>{user.fieldOfStudy || '—'}</td>

                                                <td>
                                                    {user.studyLevel === 1 || user.studyLevel === 'Associate' ? 'کاردانی' :
                                                        user.studyLevel === 2 || user.studyLevel === 'Bachelor' ? 'کارشناسی' :
                                                            user.studyLevel === 3 || user.studyLevel === 'Master' ? 'کارشناسی ارشد' :
                                                                user.studyLevel === 4 || user.studyLevel === 'Doctorate' ? 'دکتری' : '—'}
                                                </td>

                                                <td>{user.specialization || '—'}</td>

                                                <td>{user.emailConfirmed ? 'تأیید شده' : 'تأیید نشده'}</td>

                                                <td>
                                                    <button
                                                        className="admin-status-button"
                                                        disabled={busyUser === user.id}
                                                        onClick={() => void toggleUserStatus(user)}
                                                    >
                                                        {busyUser === user.id ? '...' :
                                                            isActive(user.accountStatus) ? 'فعال' : 'غیرفعال'}
                                                    </button>
                                                </td>

                                                <td>
                                                    {user.role === 1 || user.role === 'Student' ? (
                                                        <button
                                                            className="admin-action-button"
                                                            disabled={busyUser === user.id}
                                                            onClick={() => void promoteUser(user)}
                                                        >
                                                            اعطای نقش برگزارکننده
                                                        </button>
                                                    ) : '—'}
                                                </td>
                                            </tr>
                                        ))}
                                    </tbody>
                                </table>
                                {filteredUsers.length === 0 && <p className="admin-empty">کاربری پیدا نشد.</p>}
                            </div>
                        }
                    </section>
                )}


                {tab === 'events' && (
                    <section className="admin-section">
                        {!selectedEvent ? (
                            <>
                                <div className="admin-section-heading">
                                    <div>
                                        <h2>مدیریت رویدادها</h2>
                                        <p>مشاهده و مدیریت تمام رویدادهای سامانه</p>
                                    </div>
                                    <div>
                                        <button
                                            className="admin-primary-button"
                                            onClick={() => {
                                                setEditingEvent(null)
                                                setEventForm({
                                                    title: '',
                                                    description: '',
                                                    category: 'Workshop',
                                                    startsAt: '',
                                                    endsAt: '',
                                                    location: '',
                                                    capacity: 30,
                                                    coverImageKey: null,
                                                })
                                                setEventFormOpen(true)
                                            }}
                                        >
                                            ایجاد رویداد جدید
                                        </button>

                                        <button
                                            className="admin-action-button"
                                            onClick={() => void loadEvents()}
                                        >
                                            به‌روزرسانی
                                        </button>
                                    </div>
                                </div>

                                {eventFormOpen && (
                                    <form className="admin-form" onSubmit={saveEvent}>
                                        <h3>{editingEvent ? 'ویرایش رویداد' : 'ایجاد رویداد جدید'}</h3>

                                        <label>
                                            عنوان رویداد
                                            <input
                                                required
                                                maxLength={200}
                                                value={eventForm.title}
                                                onChange={e => setEventForm({ ...eventForm, title: e.target.value })}
                                            />
                                        </label>

                                        <label>
                                            توضیحات
                                            <textarea
                                                required
                                                maxLength={4000}
                                                value={eventForm.description}
                                                onChange={e => setEventForm({ ...eventForm, description: e.target.value })}
                                            />
                                        </label>

                                        <label>
                                            دسته‌بندی
                                            <select
                                                value={eventForm.category}
                                                onChange={e => setEventForm({ ...eventForm, category: e.target.value as EventCategory })}
                                            >
                                                <option value="Workshop">کارگاه</option>
                                                <option value="Seminar">سمینار</option>
                                                <option value="Competition">مسابقه</option>
                                                <option value="ScientificVisit">بازدید علمی</option>
                                                <option value="Other">سایر</option>
                                            </select>
                                        </label>

                                        <label>
                                            تاریخ و ساعت شروع
                                            <DatePicker
                                                calendar={persian}
                                                locale={persian_fa}
                                                format="YYYY/MM/DD HH:mm"
                                                value={
                                                    eventForm.startsAt
                                                        ? new DateObject({
                                                            date: new Date(eventForm.startsAt),
                                                            calendar: persian,
                                                            locale: persian_fa,
                                                        })
                                                        : null
                                                }
                                                onChange={date =>
                                                    setEventForm({
                                                        ...eventForm,
                                                        startsAt: date ? date.toDate().toISOString() : '',
                                                    })
                                                }
                                                plugins={[
                                                    <TimePicker position="bottom" />
                                                ]}
                                                calendarPosition="bottom-right"
                                                inputClass="admin-date-picker"
                                                placeholder="انتخاب تاریخ و ساعت شروع"
                                            />
                                        </label>

                                        <label>
                                            تاریخ و ساعت پایان
                                            <DatePicker
                                                calendar={persian}
                                                locale={persian_fa}
                                                format="YYYY/MM/DD HH:mm"
                                                value={eventForm.endsAt ? new Date(eventForm.endsAt) : ''}
                                                onChange={date =>
                                                    setEventForm({
                                                        ...eventForm,
                                                        endsAt: date ? date.toDate().toISOString() : '',
                                                    })
                                                }
                                                plugins={[
                                                    <TimePicker position="bottom" />
                                                ]}
                                                calendarPosition="bottom-right"
                                                inputClass="admin-date-picker"
                                                placeholder="انتخاب تاریخ و ساعت پایان"
                                            />
                                        </label>
                                        <label>
                                            مکان
                                            <input
                                                required
                                                maxLength={300}
                                                value={eventForm.location}
                                                onChange={e => setEventForm({ ...eventForm, location: e.target.value })}
                                            />
                                        </label>

                                        <label>
                                            ظرفیت
                                            <input
                                                type="number"
                                                required
                                                min={1}
                                                value={eventForm.capacity}
                                                onChange={e => setEventForm({ ...eventForm, capacity: Number(e.target.value) })}
                                            />
                                        </label>

                                        <div>
                                            <button type="submit" disabled={busyEvent === 'save'}>
                                                {busyEvent === 'save' ? 'در حال ذخیره...' : 'ذخیره رویداد'}
                                            </button>

                                            <button
                                                type="button"
                                                onClick={() => {
                                                    setEventFormOpen(false)
                                                    setEditingEvent(null)
                                                }}
                                            >
                                                انصراف
                                            </button>
                                        </div>
                                    </form>
                                )}

                                {!eventFormOpen && (
                                    <>
                                        <input
                                            className="admin-search"
                                            placeholder="جستجو بر اساس عنوان یا مکان..."
                                            value={eventSearch}
                                            onChange={e => setEventSearch(e.target.value)}
                                        />

                                        {loadingEvents ? (
                                            <p className="admin-empty">در حال دریافت رویدادها...</p>
                                        ) : (
                                            <div className="admin-table-wrapper">
                                                <table className="admin-table">
                                                    <thead>
                                                        <tr>
                                                            <th>عنوان</th>
                                                            <th>دسته‌بندی</th>
                                                            <th>تاریخ شروع</th>
                                                            <th>مکان</th>
                                                            <th>ظرفیت</th>
                                                            <th>ثبت‌نام قطعی</th>
                                                            <th>فهرست انتظار</th>
                                                            <th>وضعیت</th>
                                                            <th>عملیات</th>
                                                        </tr>
                                                    </thead>
                                                    <tbody>
                                                        {filteredEvents.map(event => (
                                                            <tr key={event.id}>
                                                                <td>{event.title}</td>
                                                                <td>{categoryLabel(event.category)}</td>
                                                                <td>
                                                                    {new Date(event.startsAt).toLocaleString('fa-IR')}
                                                                </td>
                                                                <td>{event.location}</td>
                                                                <td>{event.capacity}</td>
                                                                <td>{event.confirmedRegistrationCount}</td>
                                                                <td>{event.waitlistedRegistrationCount}</td>
                                                                <td>
                                                                    {event.isCancelled ? 'لغوشده' : 'فعال'}
                                                                </td>
                                                                <td>
                                                                    <button
                                                                        className="admin-action-button"
                                                                        disabled={busyEvent === event.id}
                                                                        onClick={() => void viewEvent(event.id)}
                                                                    >
                                                                        {busyEvent === event.id ? '...' : 'جزئیات'}
                                                                    </button>
                                                                </td>
                                                            </tr>
                                                        ))}
                                                    </tbody>

                                                </table>

                                                {filteredEvents.length === 0 && (
                                                    <p className="admin-empty">رویدادی پیدا نشد.</p>
                                                )}
                                            </div>
                                        )}
                                    </>
                                )}
                            </>
                        ) : (
                            <>
                                <div className="admin-section-heading">
                                    <h2>جزئیات رویداد</h2>

                                    <div className="admin-section-actions">
                                        {!selectedEvent.isCancelled && (
                                            <button
                                                className="admin-action-button"
                                                onClick={startEditEvent}
                                            >
                                                ویرایش رویداد
                                            </button>
                                        )}
                                        {!selectedEvent.isCancelled && (
                                            <button
                                                className="admin-action-button"
                                                disabled={busyEvent === selectedEvent.id}
                                                onClick={async () => {
                                                    if (!window.confirm('آیا از لغو این رویداد مطمئن هستید؟')) return

                                                    try {
                                                        setBusyEvent(selectedEvent.id)
                                                        await eventAdminApi.cancelEvent(
                                                            selectedEvent.id,
                                                            selectedEvent.rowVersion
                                                        )
                                                        setSuccess('رویداد با موفقیت لغو شد.')
                                                        setSelectedEvent(null)
                                                        setParticipants(null)
                                                        await loadEvents()
                                                    } catch (err) {
                                                        setError(err instanceof Error ? err.message : 'لغو رویداد ناموفق بود.')
                                                    } finally {
                                                        setBusyEvent('')
                                                    }
                                                }}
                                            >
                                                لغو رویداد
                                            </button>
                                        )}
                                        <button
                                            className="admin-action-button"
                                            onClick={() => {
                                                setSelectedEvent(null)
                                                setParticipants(null)
                                            }}
                                        >
                                            بازگشت به فهرست رویدادها
                                        </button>
                                    </div>
                                </div>

                                <p><strong>عنوان:</strong> {selectedEvent.title}</p>
                                <p><strong>توضیحات:</strong> {selectedEvent.description}</p>
                                <p><strong>دسته‌بندی:</strong> {categoryLabel(selectedEvent.category)}</p>
                                <p><strong>مکان:</strong> {selectedEvent.location}</p>
                                <p><strong>ظرفیت:</strong> {selectedEvent.capacity}</p>
                                <p>
                                    <strong>شروع:</strong>{' '}
                                    {new Date(selectedEvent.startsAt).toLocaleString('fa-IR')}
                                </p>
                                <p>
                                    <strong>پایان:</strong>{' '}
                                    {new Date(selectedEvent.endsAt).toLocaleString('fa-IR')}
                                </p>
                                <p>
                                    <strong>وضعیت:</strong>{' '}
                                    {selectedEvent.isCancelled ? 'لغوشده' : 'فعال'}
                                </p>
                                <p>
                                    <strong>برگزارکننده:</strong>{' '}
                                    {users.find(user => user.id === selectedEvent.organizerId)
                                        ? `${users.find(user => user.id === selectedEvent.organizerId)?.firstName} ${users.find(user => user.id === selectedEvent.organizerId)?.lastName}`
                                        : 'برگزارکننده یافت نشد'}
                                </p>

                                {!selectedEvent.isCancelled && (
                                    <div className="admin-form">
                                        <h3>تغییر برگزارکننده رویداد</h3>

                                        <select
                                            value={selectedOrganizerId}
                                            onChange={e => setSelectedOrganizerId(e.target.value)}
                                        >
                                            <option value="">انتخاب برگزارکننده جدید</option>

                                            {users
                                                .filter(user =>
                                                    (user.role === 2 || user.role === 'Organizer') &&
                                                    isActive(user.accountStatus)
                                                )
                                                .map(user => (
                                                    <option key={user.id} value={user.id}>
                                                        {user.firstName} {user.lastName} ({user.email})
                                                    </option>
                                                ))}
                                        </select>

                                        <button
                                            className="admin-action-button"
                                            disabled={!selectedOrganizerId || busyEvent === selectedEvent.id}
                                            onClick={async () => {
                                                if (!window.confirm('آیا از تغییر برگزارکننده این رویداد مطمئن هستید؟')) return

                                                try {
                                                    setBusyEvent(selectedEvent.id)

                                                    await eventAdminApi.changeOrganizer(
                                                        selectedEvent.id,
                                                        selectedOrganizerId,
                                                        selectedEvent.rowVersion
                                                    )

                                                    setSuccess('برگزارکننده رویداد با موفقیت تغییر کرد.')
                                                    setSelectedOrganizerId('')
                                                    await viewEvent(selectedEvent.id)
                                                    await loadEvents()
                                                } catch (err) {
                                                    setError(err instanceof Error ? err.message : 'تغییر برگزارکننده ناموفق بود.')
                                                } finally {
                                                    setBusyEvent('')
                                                }
                                            }}
                                        >
                                            تغییر برگزارکننده
                                        </button>
                                    </div>
                                )}

                                <h3>شرکت‌کنندگان قطعی</h3>
                                {participants?.confirmed.map((person, index) => (
                                    <p key={index}>
                                        {person.firstName} {person.lastName}
                                        {person.studentNumber ? ` - ${person.studentNumber}` : ''}
                                    </p>
                                ))}
                                {participants && participants.confirmed.length === 0 && (
                                    <p>شرکت‌کننده قطعی وجود ندارد.</p>
                                )}

                                <h3>فهرست انتظار</h3>
                                {participants?.waitlisted.map((person, index) => (
                                    <p key={index}>
                                        {person.firstName} {person.lastName}
                                        {person.studentNumber ? ` - ${person.studentNumber}` : ''}
                                    </p>
                                ))}
                                {participants && participants.waitlisted.length === 0 && (
                                    <p>فهرست انتظار خالی است.</p>
                                )}
                            </>
                        )}
                    </section>
                )}


                {tab === 'create-organizer' && (
                    <section className="admin-section">
                        <h2>ایجاد حساب برگزارکننده</h2>
                        <p>ایجاد حساب جدید با نقش برگزارکننده</p>

                        <form className="admin-form" onSubmit={createOrganizer}>
                            <label>نام
                                <input required value={form.firstName} onChange={e => setForm({ ...form, firstName: e.target.value })} />
                            </label>
                            <label>نام خانوادگی
                                <input required value={form.lastName} onChange={e => setForm({ ...form, lastName: e.target.value })} />
                            </label>
                            <label>ایمیل
                                <input required type="email" value={form.email} onChange={e => setForm({ ...form, email: e.target.value })} />
                            </label>
                            <label>رمز عبور اولیه
                                <input required minLength={8} type="password" value={form.initialPassword} onChange={e => setForm({ ...form, initialPassword: e.target.value })} />
                            </label>
                            <button className="admin-primary-button" disabled={busyUser === 'create'}>
                                {busyUser === 'create' ? 'در حال ایجاد...' : 'ایجاد حساب'}
                            </button>
                        </form>
                    </section>
                )}
            </main>
        </div>
    )
}

export default AdminDashboard
