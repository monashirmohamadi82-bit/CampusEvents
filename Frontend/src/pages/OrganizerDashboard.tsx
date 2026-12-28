
import { useEffect, useState } from 'react'
import {
    organizerApi,
    type ManagedEvent,
    type ManagedEventDetails,
    type EventParticipant,
    type EventRequest,
} from '../services/organizerApi'
import {
    studentApi,
    type StudentProfile,
} from '../services/studentApi'
import './OrganizerDashboard.css'
import { getApiBaseUrl } from '../services/api'
import DatePickerImport, { DateObject } from 'react-multi-date-picker'
import persian from 'react-date-object/calendars/persian'
import persian_fa from 'react-date-object/locales/persian_fa'

const DatePicker =
    (DatePickerImport as unknown as { default?: typeof DatePickerImport }).default
    ?? DatePickerImport

const API_URL = getApiBaseUrl()

type EventFormData = {
    title: string
    description: string
    category: number
    startsAt: string
    endsAt: string
    location: string
    capacity: number
}

const emptyEvent: EventFormData = {
    title: '',
    description: '',
    category: 0,
    startsAt: '',
    endsAt: '',
    location: '',
    capacity: 30,
}

function toLocalDateTime(value: string) {
    if (!value) return ''

    const date = new Date(value)

    if (Number.isNaN(date.getTime())) return ''

    const offset = date.getTimezoneOffset()

    return new Date(date.getTime() - offset * 60000)
        .toISOString()
        .slice(0, 16)
}

function toPersianDateObject(value: string) {
    if (!value) return null

    return new DateObject({
        date: new Date(value),
        calendar: persian,
        locale: persian_fa,
    })
}

function updateDateTime(
    selectedDate: DateObject | null,
    currentValue: string,
) {
    if (!selectedDate) return ''

    const date = selectedDate.toDate()
    const current = currentValue ? new Date(currentValue) : new Date()

    date.setHours(
        current.getHours(),
        current.getMinutes(),
        0,
        0,
    )

    const pad = (value: number) => String(value).padStart(2, '0')

    return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`
}

function getCategoryName(category: number | string) {
    const categories = ['کارگاه', 'سمینار', 'مسابقه', 'بازدید علمی', 'سایر']
    if (typeof category === 'string') {
        const names: Record<string, string> = {
            Workshop: 'کارگاه',
            Seminar: 'سمینار',
            Competition: 'مسابقه',
            ScientificVisit: 'بازدید علمی',
            Other: 'سایر',
        }
        return names[category] ?? category
    }
    return categories[category] ?? 'سایر'
}
type OrganizerTab =
    | 'overview'
    | 'events'
    | 'stats'
    | 'profile'
    | 'create'
    | 'edit'
    | 'participants'

export default function OrganizerDashboard() {
    const [events, setEvents] = useState<ManagedEvent[]>([])
    const [profile, setProfile] = useState<StudentProfile | null>(null)
    const [loading, setLoading] = useState(true)
    const [error, setError] = useState('')
    const [message, setMessage] = useState('')

    const [editingEventId, setEditingEventId] = useState<string | null>(null)
    const [eventForm, setEventForm] = useState<EventFormData>(emptyEvent)
    const [saving, setSaving] = useState(false)
    const [selectedImage, setSelectedImage] = useState<File | null>(null)
    const [imagePreview, setImagePreview] = useState('')
    const [existingImageKey, setExistingImageKey] = useState<string | null>(null)
    const [activeTab, setActiveTab] = useState<OrganizerTab>('overview')
    const [mobileMenuOpen, setMobileMenuOpen] = useState(false)

    const [participants, setParticipants] = useState<{
        confirmed: EventParticipant[]
        waitlisted: EventParticipant[]
    } | null>(null)
    const [participantsTitle, setParticipantsTitle] = useState('')

    const [profileForm, setProfileForm] = useState({
        firstName: '',
        lastName: '',
        email: '',
    })

    async function loadDashboard() {
        try {
            setLoading(true)
            setError('')

            const [eventsResult, profileResult] = await Promise.all([
                organizerApi.getEvents(),
                studentApi.getProfile(),
            ])

            setEvents(eventsResult)
            setProfile(profileResult)
            setProfileForm({
                firstName: profileResult.firstName,
                lastName: profileResult.lastName,
                email: profileResult.email,
            })
        } catch (err) {
            setError(err instanceof Error ? err.message : 'خطا در دریافت اطلاعات')
        } finally {
            setLoading(false)
        }
    }

    useEffect(() => {
        void loadDashboard()
    }, [])

    useEffect(() => {
        if (!selectedImage) {
            setImagePreview('')
            return
        }

        const previewUrl = URL.createObjectURL(selectedImage)
        setImagePreview(previewUrl)

        return () => URL.revokeObjectURL(previewUrl)
    }, [selectedImage])

    const activeEvents = events.filter(event => !event.isCancelled)
    const cancelledEvents = events.filter(event => event.isCancelled)

    const currentImageUrl = selectedImage
        ? imagePreview
        : existingImageKey
            ? `${API_URL}/uploads/events/${encodeURIComponent(existingImageKey)}`
            : ''

    function showMessage(text: string) {
        setMessage(text)
        setError('')
    }

    async function handleProfileSave(e: React.FormEvent) {
        e.preventDefault()

        try {
            setSaving(true)
            setError('')
            setMessage('')

            const result = await studentApi.updateProfile({
                firstName: profileForm.firstName.trim(),
                lastName: profileForm.lastName.trim(),
                email: profileForm.email.trim(),
            })

            setProfile(result.profile)
            setProfileForm({
                firstName: result.profile.firstName,
                lastName: result.profile.lastName,
                email: result.profile.email,
            })

            setActiveTab('overview')

            showMessage(
                result.pendingEmail
                    ? 'اطلاعات پروفایل ذخیره شد. برای تأیید ایمیل جدید، صندوق ورودی خود را بررسی کنید.'
                    : 'پروفایل با موفقیت به‌روزرسانی شد.',
            )
        } catch (err) {
            setError(err instanceof Error ? err.message : 'ویرایش پروفایل ناموفق بود')
        } finally {
            setSaving(false)
        }
    }

    function openCreateForm() {
        setEditingEventId(null)
        setEventForm(emptyEvent)
        setSelectedImage(null)
        setExistingImageKey(null)
        setImagePreview('')
        setActiveTab('create')
        setError('')
        setMessage('')
    }

    async function openEditForm(event: ManagedEvent) {
        try {
            setError('')
            setMessage('')

            const details: ManagedEventDetails =
                await organizerApi.getEvent(event.id)

            setSelectedImage(null)
            setExistingImageKey(details.coverImageKey ?? null)

            setEditingEventId(event.id)
            setEventForm({
                title: details.title,
                description: details.description,
                category: typeof details.category === 'number'
                    ? details.category
                    : ['Workshop', 'Seminar', 'Competition', 'ScientificVisit', 'Other']
                        .indexOf(details.category),
                startsAt: toLocalDateTime(details.startsAt),
                endsAt: toLocalDateTime(details.endsAt),
                location: details.location,
                capacity: details.capacity,
            })
            setActiveTab('edit')
        } catch (err) {
            setError(err instanceof Error ? err.message : 'دریافت اطلاعات رویداد ناموفق بود')
        }
    }

    async function handleEventSave(e: React.FormEvent) {
        e.preventDefault()
        if (!eventForm.startsAt || !eventForm.endsAt) {
            setError('تاریخ شروع و پایان را انتخاب کنید.')
            return
        }

        if (new Date(eventForm.endsAt) <= new Date(eventForm.startsAt)) {
            setError('زمان پایان باید بعد از زمان شروع باشد.')
            return
        }
        try {
            setSaving(true)
            setError('')
            setMessage('')

            const data: EventRequest = {
                title: eventForm.title.trim(),
                description: eventForm.description.trim(),
                category: eventForm.category,
                startsAt: new Date(eventForm.startsAt).toISOString(),
                endsAt: new Date(eventForm.endsAt).toISOString(),
                location: eventForm.location.trim(),
                capacity: eventForm.capacity,
                coverImageKey: null,
            }

            let savedEventId = editingEventId

            if (editingEventId) {
                const details = await organizerApi.getEvent(editingEventId)
                await organizerApi.updateEvent(
                    editingEventId,
                    {
                        ...data,
                        coverImageKey: details.coverImageKey ?? null,
                    },
                    details.rowVersion,
                )
            } else {
                const createdEvent = await organizerApi.createEvent(data)
                savedEventId = createdEvent.id
            }

            if (selectedImage && savedEventId) {
                await organizerApi.uploadEventImage(savedEventId, selectedImage)
            }

            showMessage(
                editingEventId
                    ? 'رویداد با موفقیت ویرایش شد.'
                    : 'رویداد جدید با موفقیت ایجاد شد.',
            )

            setActiveTab('events')
            await loadDashboard()
        } catch (err) {
            setError(err instanceof Error ? err.message : 'ذخیره رویداد ناموفق بود')
        } finally {
            setSaving(false)
        }
    }

    async function handleCancel(event: ManagedEvent) {
        if (!window.confirm(`آیا از لغو رویداد «${event.title}» مطمئن هستید؟`)) {
            return
        }

        try {
            setError('')
            setMessage('')

            const details = await organizerApi.getEvent(event.id)
            await organizerApi.cancelEvent(event.id, details.rowVersion)

            showMessage('رویداد با موفقیت لغو شد.')
            await loadDashboard()
        } catch (err) {
            setError(err instanceof Error ? err.message : 'لغو رویداد ناموفق بود')
        }
    }

    async function handleParticipants(event: ManagedEvent) {
        try {
            setError('')
            setMessage('')

            const result = await organizerApi.getParticipants(event.id)
            setParticipants(result)
            setParticipantsTitle(event.title)
            setActiveTab('participants')
        } catch (err) {
            setError(err instanceof Error ? err.message : 'دریافت شرکت‌کنندگان ناموفق بود')
        }
    }

    return (
        <main className="organizer-dashboard">
            <aside className={`organizer-sidebar ${mobileMenuOpen ? 'mobile-open' : ''}`}>
                <div className="organizer-brand">
                    <span>CE</span>
                    <div>
                        <strong>Campus Events</strong>
                        <small>سامانه مدیریت رویدادها</small>
                    </div>
                </div>

                <div className="organizer-user">
                    <div className="organizer-avatar">
                        {profile?.firstName?.charAt(0) ?? 'ب'}
                    </div>
                    <div>
                        <strong>
                            {profile
                                ? `${profile.firstName} ${profile.lastName}`
                                : 'در حال دریافت...'}
                        </strong>
                        <small>برگزارکننده</small>
                    </div>
                </div>

                <nav className="organizer-nav">
                    <button
                        className={activeTab === 'overview' ? 'active' : ''}
                        onClick={() => {
                            setActiveTab('overview')
                            setMobileMenuOpen(false)
                        }}
                    >
                        داشبورد
                    </button>

                    <button
                        className={activeTab === 'events' ? 'active' : ''}
                        onClick={() => {
                            setActiveTab('events')
                            setMobileMenuOpen(false)
                        }}
                    >
                        رویدادهای من
                    </button>


                    <button
                        className={activeTab === 'stats' ? 'active' : ''}
                        onClick={() => {
                            setActiveTab('stats')
                            setMobileMenuOpen(false)
                        }}
                    >
                        آمار رویدادها
                    </button>

                    <button
                        className={activeTab === 'profile' ? 'active' : ''}
                        onClick={() => {
                            setActiveTab('profile')
                            setMobileMenuOpen(false)
                        }}
                    >
                        پروفایل من
                    </button>

                    <button
                        className="create-event-nav"
                        onClick={() => {
                            openCreateForm()
                            setMobileMenuOpen(false)
                        }}
                    >
                        + ایجاد رویداد
                    </button>
                </nav>
            </aside>

            <div className="organizer-main">
                <button
                    type="button"
                    className="organizer-mobile-toggle"
                    onClick={() => setMobileMenuOpen(!mobileMenuOpen)}
                    aria-label="باز کردن منو"
                    aria-expanded={mobileMenuOpen}
                >
                    ☰
                </button>
                <header className="organizer-header" id="organizer-home">
                    <div>
                        <h1>
                            {activeTab === 'overview' && 'داشبورد برگزارکننده'}
                            {activeTab === 'events' && 'رویدادهای من'}
                            {activeTab === 'stats' && 'آمار رویدادها'}
                            {activeTab === 'profile' && 'پروفایل من'}
                            {activeTab === 'create' && 'ایجاد رویداد جدید'}
                            {activeTab === 'edit' && 'ویرایش رویداد'}
                            {activeTab === 'participants' && 'شرکت‌کنندگان'}
                        </h1>
                        <p>مدیریت رویدادها و شرکت‌کنندگان</p>
                    </div>

                </header>

                {error && <p className="organizer-error" role="alert">{error}</p>}
                {message && <p className="organizer-success" role="status">{message}</p>}

                {activeTab === 'overview' && (
                    <>
                        <section className="organizer-welcome">
                            <h2>خوش آمدید{profile ? `، ${profile.firstName}` : ''}!</h2>
                            <p>از این بخش می‌توانید رویدادهای خود را مدیریت کنید.</p>
                        </section>

                        <section className="organizer-stats">
                            <article>
                                <span>کل رویدادها</span>
                                <strong>{events.length}</strong>
                            </article>
                            <article>
                                <span>رویدادهای فعال</span>
                                <strong>{activeEvents.length}</strong>
                            </article>
                            <article>
                                <span>رویدادهای لغوشده</span>
                                <strong>{cancelledEvents.length}</strong>
                            </article>
                        </section>

                        <section className="organizer-section">
                            <div className="organizer-section-heading">
                                <h2>رویدادهای پیش‌رو</h2>
                                <button type="button" onClick={() => setActiveTab('events')}>
                                    مشاهده همه
                                </button>
                            </div>

                            {loading ? (
                                <p className="organizer-empty">در حال دریافت اطلاعات...</p>
                            ) : (
                                <div className="organizer-event-list">
                                    {activeEvents.slice(0, 3).map(event => (
                                        <article
                                            key={event.id}
                                            className="organizer-event"
                                            onClick={() => window.location.href = `/events/${event.id}`}
                                            style={{ cursor: 'pointer' }}
                                        >

                                            {event.coverImageKey && (
                                                <img
                                                    src={`${API_URL}/uploads/events/${encodeURIComponent(event.coverImageKey)}`}
                                                    alt={`تصویر ${event.title}`}
                                                    className="organizer-event-image"
                                                />
                                            )}

                                            <h3>{event.title}</h3>
                                            <p>مکان: {event.location}</p>
                                            <p>ظرفیت: {event.capacity} نفر</p>

                                            <div className="organizer-event-actions">
                                                <button
                                                    type="button"
                                                    onClick={() => {
                                                        window.location.href = `/events/${event.id}`
                                                    }}
                                                >
                                                    مشاهده جزئیات
                                                </button>

                                                <button
                                                    type="button"
                                                    onClick={(e) => {
                                                        e.stopPropagation()
                                                        void openEditForm(event)
                                                    }}
                                                >
                                                    ویرایش
                                                </button>
                                            </div>
                                        </article>
                                    ))}
                                </div>
                            )}
                        </section>
                    </>
                )}

                {activeTab === 'events' && (
                    <section className="organizer-section">
                        {loading ? (
                            <p className="organizer-empty">در حال دریافت اطلاعات...</p>
                        ) : events.length === 0 ? (
                            <p className="organizer-empty">هنوز رویدادی ایجاد نکرده‌اید.</p>
                        ) : (
                            <div className="organizer-event-list">
                                {events.map(event => (
                                    <article
                                        key={event.id}
                                        className="organizer-event"
                                        onClick={() => window.location.href = `/events/${event.id}`}
                                        style={{ cursor: 'pointer' }}
                                    >
                                        {event.coverImageKey && (
                                            <img
                                                src={`${API_URL}/uploads/events/${encodeURIComponent(event.coverImageKey)}`}
                                                alt={`تصویر ${event.title}`}
                                                className="organizer-event-image"
                                            />
                                        )}

                                        <span className="organizer-event-category">
                                            {getCategoryName(event.category)}
                                        </span>

                                        <h3>{event.title}</h3>
                                        <p>مکان: {event.location}</p>
                                        <p>ظرفیت: {event.capacity} نفر</p>
                                        <p>ثبت‌نام تأییدشده: {event.confirmedRegistrationCount}</p>
                                        <p>فهرست انتظار: {event.waitlistedRegistrationCount}</p>

                                        <span className={`organizer-status ${event.isCancelled ? 'cancelled' : 'active'}`}>
                                            {event.isCancelled ? 'لغوشده' : 'فعال'}
                                        </span>

                                        <button
                                            type="button"
                                            onClick={() => {
                                                window.location.href = `/events/${event.id}`
                                            }}
                                        >
                                            مشاهده جزئیات
                                        </button>

                                        <div className="organizer-event-actions">
                                            <button
                                                onClick={(e) => {
                                                    e.stopPropagation()
                                                    void handleParticipants(event)
                                                }}
                                            >
                                                شرکت‌کنندگان
                                            </button>

                                            {!event.isCancelled && (
                                                <>
                                                    <button
                                                        type="button"
                                                        onClick={(e) => {
                                                            e.stopPropagation()
                                                            void openEditForm(event)
                                                        }}
                                                    >
                                                        ویرایش
                                                    </button>
                                                    <button
                                                        onClick={(e) => {
                                                            e.stopPropagation()
                                                            void handleCancel(event)
                                                        }}
                                                    >
                                                        لغو رویداد
                                                    </button>
                                                </>
                                            )}
                                        </div>
                                    </article>
                                ))}
                            </div>
                        )}
                    </section>
                )}

                {activeTab === 'stats' && (
                    <section className="organizer-stats">
                        <article><span>کل رویدادها</span><strong>{events.length}</strong></article>
                        <article><span>رویدادهای فعال</span><strong>{activeEvents.length}</strong></article>
                        <article><span>رویدادهای لغوشده</span><strong>{cancelledEvents.length}</strong></article>
                    </section>
                )}

                {activeTab === 'profile' && (
                    <section className="organizer-panel">
                        <h2>ویرایش پروفایل</h2>
                        <form onSubmit={handleProfileSave}>
                            <label>نام</label>
                            <input required value={profileForm.firstName}
                                onChange={e => setProfileForm({ ...profileForm, firstName: e.target.value })} />

                            <label>نام خانوادگی</label>
                            <input required value={profileForm.lastName}
                                onChange={e => setProfileForm({ ...profileForm, lastName: e.target.value })} />

                            <label>ایمیل</label>
                            <input type="email" required value={profileForm.email}
                                onChange={e => setProfileForm({ ...profileForm, email: e.target.value })} />

                            <div className="organizer-event-actions">
                                <button disabled={saving} type="submit">
                                    {saving ? 'در حال ذخیره...' : 'ذخیره تغییرات'}
                                </button>
                            </div>

                            <button
                                type="button"
                                onClick={() => setActiveTab('overview')}
                            >
                                بازگشت
                            </button>
                        </form>
                    </section>
                )}

                {(activeTab === 'create' || activeTab === 'edit') && (
                    <section className="organizer-panel">
                        <h2>{activeTab === 'edit' ? 'ویرایش رویداد' : 'ایجاد رویداد جدید'}</h2>

                        <form onSubmit={handleEventSave}>
                            <label>عنوان رویداد</label>
                            <input required maxLength={200} value={eventForm.title}
                                onChange={e => setEventForm({ ...eventForm, title: e.target.value })} />

                            <label>توضیحات</label>
                            <textarea required maxLength={4000} value={eventForm.description}
                                onChange={e => setEventForm({ ...eventForm, description: e.target.value })} />

                            <label>دسته‌بندی</label>
                            <select value={eventForm.category}
                                onChange={e => setEventForm({ ...eventForm, category: Number(e.target.value) })}>
                                <option value={0}>کارگاه</option>
                                <option value={1}>سمینار</option>
                                <option value={2}>مسابقه</option>
                                <option value={3}>بازدید علمی</option>
                                <option value={4}>سایر</option>
                            </select>
                            <label>تاریخ و ساعت شروع</label>
                            <div className="organizer-date-time">
                                <DatePicker
                                    calendar={persian}
                                    locale={persian_fa}
                                    format="YYYY/MM/DD"
                                    value={toPersianDateObject(eventForm.startsAt)}
                                    onChange={date =>
                                        setEventForm({
                                            ...eventForm,
                                            startsAt: updateDateTime(date, eventForm.startsAt),
                                        })
                                    }
                                    calendarPosition="bottom-right"
                                    placeholder="تاریخ شروع"
                                />

                                <input
                                    type="time"
                                    value={eventForm.startsAt.slice(11, 16)}
                                    onChange={e =>
                                        setEventForm({
                                            ...eventForm,
                                            startsAt: eventForm.startsAt
                                                ? `${eventForm.startsAt.slice(0, 11)}${e.target.value}`
                                                : '',
                                        })
                                    }
                                />
                            </div>

                            <label>تاریخ و ساعت پایان</label>
                            <div className="organizer-date-time">
                                <DatePicker
                                    calendar={persian}
                                    locale={persian_fa}
                                    format="YYYY/MM/DD"
                                    value={toPersianDateObject(eventForm.endsAt)}
                                    onChange={date =>
                                        setEventForm({
                                            ...eventForm,
                                            endsAt: updateDateTime(date, eventForm.endsAt),
                                        })
                                    }
                                    calendarPosition="bottom-right"
                                    placeholder="تاریخ پایان"
                                />

                                <input
                                    type="time"
                                    value={eventForm.endsAt.slice(11, 16)}
                                    onChange={e =>
                                        setEventForm({
                                            ...eventForm,
                                            endsAt: eventForm.endsAt
                                                ? `${eventForm.endsAt.slice(0, 11)}${e.target.value}`
                                                : '',
                                        })
                                    }
                                />
                            </div>

                            <label>مکان</label>
                            <input required maxLength={300} value={eventForm.location}
                                onChange={e => setEventForm({ ...eventForm, location: e.target.value })} />

                            <label>ظرفیت</label>
                            <input type="number" min={1} required value={eventForm.capacity}
                                onChange={e => setEventForm({ ...eventForm, capacity: Number(e.target.value) })} />

                            <label>تصویر رویداد</label>
                            <input type="file" accept="image/jpeg,image/png,image/webp"
                                onChange={e => {
                                    const file = e.target.files?.[0] ?? null
                                    if (!file) return

                                    if (file.size > 5 * 1024 * 1024) {
                                        setError('حجم تصویر نباید بیشتر از ۵ مگابایت باشد.')
                                        e.target.value = ''
                                        return
                                    }

                                    setError('')
                                    setSelectedImage(file)
                                }} />

                            {currentImageUrl && (
                                <div className="organizer-image-preview">
                                    <img src={currentImageUrl} alt="پیش‌نمایش تصویر رویداد"
                                        style={{ maxWidth: '300px', maxHeight: '200px', objectFit: 'cover' }} />
                                </div>
                            )}

                            <div className="organizer-event-actions">
                                <button disabled={saving} type="submit">
                                    {saving ? 'در حال ذخیره...' : 'ذخیره'}
                                </button>
                                <button type="button" onClick={() => setActiveTab('events')}>
                                    انصراف
                                </button>
                            </div>
                        </form>
                    </section>
                )}

                {activeTab === 'participants' && participants && (
                    <section className="organizer-panel">
                        <h2>شرکت‌کنندگان: {participantsTitle}</h2>

                        <h3>ثبت‌نام تأییدشده ({participants.confirmed.length})</h3>
                        {participants.confirmed.length === 0 ? <p>هنوز شرکت‌کننده تأییدشده‌ای وجود ندارد.</p> : (
                            <ul>
                                {participants.confirmed.map((person, index) => (
                                    <li key={index}>
                                        {person.firstName} {person.lastName}
                                        {person.studentNumber ? ` - ${person.studentNumber}` : ''}
                                    </li>
                                ))}
                            </ul>
                        )}

                        <h3>فهرست انتظار ({participants.waitlisted.length})</h3>
                        {participants.waitlisted.length === 0 ? <p>فهرست انتظار خالی است.</p> : (
                            <ul>
                                {participants.waitlisted.map((person, index) => (
                                    <li key={index}>
                                        {person.firstName} {person.lastName}
                                        {person.studentNumber ? ` - ${person.studentNumber}` : ''}
                                    </li>
                                ))}
                            </ul>
                        )}

                        <button type="button" onClick={() => setActiveTab('events')}>
                            بازگشت به رویدادها
                        </button>
                    </section>
                )}
            </div>
        </main>
    )
}
