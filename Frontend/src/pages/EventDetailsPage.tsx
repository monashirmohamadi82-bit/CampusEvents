import { useEffect, useState } from 'react'
import { getApiBaseUrl } from '../services/api'
import './EventDetailsPage.css'

interface EventDetails {
    id: string
    title: string
    description: string
    category: number | string
    startsAt: string
    endsAt: string
    location: string
    capacity: number
    confirmedRegistrationCount?: number
    availableCapacity?: number
    coverImageKey: string | null
    isCancelled?: boolean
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

function formatDate(value: string) {
    return new Intl.DateTimeFormat('fa-IR', {
        dateStyle: 'long',
        timeStyle: 'short',
    }).format(new Date(value))
}

function EventDetailsPage() {
    const [event, setEvent] = useState<EventDetails | null>(null)
    const [loading, setLoading] = useState(true)
    const [error, setError] = useState('')
    const eventId = window.location.pathname.split('/')[2]

    useEffect(() => {
        async function loadEvent() {
            try {
                const apiBaseUrl = getApiBaseUrl()
                const token = sessionStorage.getItem('accessToken')
                const role = sessionStorage.getItem('userRole')

                const isManager =
                    role === '2' ||
                    role === '3' ||
                    role === 'Organizer' ||
                    role === 'Admin'

                const endpoint = isManager
                    ? `/api/events/${eventId}/manage`
                    : `/api/events/${eventId}`

                const response = await fetch(`${apiBaseUrl}${endpoint}`, {
                    headers: {
                        ...(token
                            ? { Authorization: `Bearer ${token}` }
                            : {}),
                    },
                })

                if (!response.ok) {
                    throw new Error('رویداد موردنظر پیدا نشد یا اجازه دسترسی ندارید.')
                }

                const data: EventDetails = await response.json()
                setEvent(data)
            } catch {
                setError('دریافت اطلاعات رویداد با مشکل مواجه شد.')
            } finally {
                setLoading(false)
            }
        }

        if (eventId) {
            void loadEvent()
        } else {
            setError('شناسه رویداد معتبر نیست.')
            setLoading(false)
        }
    }, [eventId])

    if (loading) {
        return <div className="event-details-message">در حال دریافت اطلاعات رویداد...</div>
    }

    if (error || !event) {
        return <div className="event-details-message">{error || 'رویداد پیدا نشد.'}</div>
    }

    const isPast = new Date(event.endsAt).getTime() < Date.now()

    const imageUrl = event.coverImageKey
        ? `${getApiBaseUrl()}/uploads/events/${encodeURIComponent(event.coverImageKey)}`
        : '/university-campus.jpg'

    return (
        <div className="event-details-page" dir="rtl">
            <header className="details-header">
                <a href="/" className="details-brand">🎓 Campus.Events</a>
                <a
                    href={
                        sessionStorage.getItem('userRole') === '2' ||
                            sessionStorage.getItem('userRole') === 'Organizer'
                            ? '/organizer/dashboard'
                            : sessionStorage.getItem('userRole') === '3' ||
                                sessionStorage.getItem('userRole') === 'Admin'
                                ? '/admin/dashboard'
                                : sessionStorage.getItem('userRole') === '1' ||
                                    sessionStorage.getItem('userRole') === 'Student'
                                    ? '/student/dashboard'
                                    : '/events'
                    }
                    className="details-back"
                >
                    {sessionStorage.getItem('userRole') === '2' ||
                        sessionStorage.getItem('userRole') === 'Organizer'
                        ? 'بازگشت به پنل برگزارکننده'
                        : sessionStorage.getItem('userRole') === '3' ||
                            sessionStorage.getItem('userRole') === 'Admin'
                            ? 'بازگشت به پنل مدیریت'
                            : sessionStorage.getItem('userRole') === '1' ||
                                sessionStorage.getItem('userRole') === 'Student'
                                ? 'بازگشت به داشبورد دانشجو'
                                : 'بازگشت به رویدادها'}
                </a>
            </header>

            <main className="event-details-container">
                <div className="details-image">
                    <img src={imageUrl} alt={event.title} />
                </div>

                <div className="details-content">
                    <span className="details-category">
                        {categoryNames[String(event.category)] ?? 'رویداد'}
                    </span>

                    {event.isCancelled && (
                        <p>وضعیت: لغو شده</p>
                    )}

                    {!event.isCancelled && isPast && (
                        <p>وضعیت: برگزار شده</p>
                    )}

                    <h1>{event.title}</h1>

                    <p className="details-description">
                        {event.description || 'توضیحاتی برای این رویداد ثبت نشده است.'}
                    </p>

                    <div className="details-information">
                        <div>
                            <strong>تاریخ و ساعت شروع</strong>
                            <span>{formatDate(event.startsAt)}</span>
                        </div>

                        <div>
                            <strong>تاریخ و ساعت پایان</strong>
                            <span>{formatDate(event.endsAt)}</span>
                        </div>

                        <div>
                            <strong>محل برگزاری</strong>
                            <span>{event.location}</span>
                        </div>

                        <div>
                            <strong>ظرفیت کل</strong>
                            <span>{event.capacity} نفر</span>
                        </div>

                        {event.confirmedRegistrationCount !== undefined && (
                            <div>
                                <strong>تعداد ثبت‌نام قطعی</strong>
                                <span>{event.confirmedRegistrationCount} نفر</span>
                            </div>
                        )}

                        {event.availableCapacity !== undefined && (
                            <div>
                                <strong>ظرفیت باقی‌مانده</strong>
                                <span>{event.availableCapacity} نفر</span>
                            </div>
                        )}
                    </div>

                    {!isPast && !event.isCancelled && (
                        <a className="details-register-button" href="/login">
                            ورود / ثبت‌نام برای شرکت در رویداد
                        </a>
                    )}
                </div>
            </main>
        </div>
    )
}

export default EventDetailsPage
