
import { getApiBaseUrl } from './api'

const API_URL = getApiBaseUrl()

export type EventCategory =
    | 'Workshop'
    | 'Seminar'
    | 'Competition'
    | 'ScientificVisit'
    | 'Other'
    | number

export type RegistrationStatus =
    | 'Confirmed'
    | 'Waitlisted'
    | 'Cancelled'
    | number

export interface StudentProfile {
    id: string
    firstName: string
    lastName: string
    email: string
    role: string | number
    studentNumber?: string | null
    fieldOfStudy?: string | null
    studyLevel?: string | number | null
    specialization?: string | null
    accountStatus: string | number
    deactivationReason?: string | null
}

export interface EventItem {
    id: string
    title: string
    description: string
    category: EventCategory
    startsAt: string
    endsAt: string
    location: string
    capacity: number
    confirmedRegistrationCount: number
    remainingCapacity: number
    coverImageKey?: string | null
}

export interface EventDetails extends EventItem {
    currentUserRegistration?: {
        registrationStatus: RegistrationStatus
        waitlistPosition?: number | null
    } | null
}

export interface StudentRegistration {
    eventId: string
    title: string
    category: EventCategory
    startsAt: string
    endsAt: string
    location: string
    coverImageKey?: string | null
    registrationStatus: RegistrationStatus
    isEventCancelled: boolean
    registeredAt: string
    waitlistPosition?: number | null
}

export interface UpdateProfileRequest {
    firstName: string
    lastName: string
    email?: string | null
    studentNumber?: string | null
    fieldOfStudy?: string | null
    studyLevel?: number | null
    specialization?: string | null
}

function getToken(): string | null {
    return sessionStorage.getItem('accessToken')
}

async function request<T>(
    path: string,
    options: RequestInit = {},
): Promise<T> {
    const token = getToken()

    const response = await fetch(`${API_URL}${path}`, {
        ...options,
        credentials: 'include',
        headers: {
            ...(options.body ? { 'Content-Type': 'application/json' } : {}),
            ...(token ? { Authorization: `Bearer ${token}` } : {}),
            ...options.headers,
        },
    })

    if (!response.ok) {
        let message = 'خطا در ارتباط با سرور'

        try {
            const error = await response.json()
            message = error.detail || error.title || message

            if (error.errors) {
                message = Object.values(error.errors).flat().join(' ')
            }
        } catch {
            // پاسخ خطا JSON نبود
        }

        throw new Error(message)
    }

    if (response.status === 204) {
        return undefined as T
    }

    return response.json() as Promise<T>
}

export const studentApi = {
    getProfile: () =>
        request<StudentProfile>('/api/users/me'),

    updateProfile: (data: UpdateProfileRequest) =>
        request<{ profile: StudentProfile; pendingEmail?: string | null }>(
            '/api/users/me',
            {
                method: 'PUT',
                body: JSON.stringify(data),
            },
        ),

    getEvents: (title = '', category = '') => {
        const params = new URLSearchParams()

        if (title) params.set('title', title)
        if (category) params.set('category', category)

        const query = params.toString()
        return request<EventItem[]>(
            `/api/events${query ? `?${query}` : ''}`,
        )
    },

    getEvent: (eventId: string) =>
        request<EventDetails>(`/api/events/${eventId}`),

    getMyRegistrations: () =>
        request<StudentRegistration[]>('/api/events/registrations/me'),

    register: (eventId: string) =>
        request<unknown>(`/api/events/${eventId}/registrations`, {
            method: 'POST',
        }),

    cancelRegistration: (eventId: string) =>
        request<void>(`/api/events/${eventId}/registrations/me`, {
            method: 'DELETE',
        }),

    deactivateAccount: () =>
        request<void>('/api/users/me/deactivate', {
            method: 'POST',
        }),

    logout: () =>
        request<void>('/api/auth/logout', {
            method: 'POST',
        }),
}
