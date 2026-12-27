
import { getApiBaseUrl } from './api'

const API_URL = getApiBaseUrl()

export type EventCategory =
    | 'Workshop' | 'Seminar' | 'Competition' | 'ScientificVisit' | 'Other'
    | 0 | 1 | 2 | 3 | 4

export interface ManagedEvent {
    id: string
    title: string
    category: EventCategory
    startsAt: string
    endsAt: string
    location: string
    capacity: number
    confirmedRegistrationCount: number
    waitlistedRegistrationCount: number
    isCancelled: boolean
    coverImageKey: string | null
}

export interface EventDetails {
    id: string
    title: string
    description: string
    category: EventCategory
    startsAt: string
    endsAt: string
    location: string
    capacity: number
    createdByUserId: string
    organizerId: string
    isCancelled: boolean
    coverImageKey: string | null
    createdAt: string
    updatedAt: string
    rowVersion: string
}

export interface EventRequest {
    title: string
    description: string
    category: EventCategory
    startsAt: string
    endsAt: string
    location: string
    capacity: number
    coverImageKey: string | null
}

export interface EventParticipant {
    firstName: string
    lastName: string
    studentNumber: string | null
}

export interface EventParticipants {
    eventId: string
    confirmed: EventParticipant[]
    waitlisted: EventParticipant[]
}

async function request<T>(
    path: string,
    options: RequestInit = {},
): Promise<T> {
    const token = sessionStorage.getItem('accessToken')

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
            // پاسخ سرور JSON نیست
        }

        throw new Error(message)
    }

    if (response.status === 204) {
        return undefined as T
    }

    return response.json() as Promise<T>
}

const eventAdminApi = {
    getEvents: () =>
        request<ManagedEvent[]>('/api/events/managed'),

    getEvent: (id: string) =>
        request<EventDetails>(`/api/events/${id}/manage`),

    getParticipants: (id: string) =>
        request<EventParticipants>(`/api/events/${id}/participants`),

    createEvent: (data: EventRequest) =>
        request<EventDetails>('/api/events', {
            method: 'POST',
            body: JSON.stringify(data),
        }),

    updateEvent: (id: string, data: EventRequest & { rowVersion: string }) =>
        request<EventDetails>(`/api/events/${id}`, {
            method: 'PUT',
            body: JSON.stringify(data),
        }),

    cancelEvent: (id: string, rowVersion: string) =>
        request<void>(`/api/events/${id}/cancel`, {
            method: 'POST',
            body: JSON.stringify({ rowVersion }),
        }),

    changeOrganizer: (id: string, organizerId: string, rowVersion: string) =>
        request<EventDetails>(`/api/events/${id}/organizer`, {
            method: 'PUT',
            body: JSON.stringify({ organizerId, rowVersion }),
        }),
}

export default eventAdminApi
