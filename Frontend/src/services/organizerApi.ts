
import { getApiBaseUrl } from './api'

const API_URL = getApiBaseUrl()

export interface ManagedEvent {
    id: string
    title: string
    category: number | string
    startsAt: string
    endsAt: string
    location: string
    capacity: number
    confirmedRegistrationCount: number
    waitlistedRegistrationCount: number
    isCancelled: boolean
    coverImageKey?: string | null
}

export interface ManagedEventDetails {
    id: string
    title: string
    description: string
    category: number | string
    startsAt: string
    endsAt: string
    location: string
    capacity: number
    createdByUserId: string
    organizerId: string
    isCancelled: boolean
    coverImageKey?: string | null
    createdAt: string
    updatedAt: string
    rowVersion: string
}

export interface EventParticipant {
    firstName: string
    lastName: string
    studentNumber?: string | null
}

export interface EventParticipants {
    eventId: string
    confirmed: EventParticipant[]
    waitlisted: EventParticipant[]
}

export interface EventRequest {
    title: string
    description: string
    category: number
    startsAt: string
    endsAt: string
    location: string
    capacity: number
    coverImageKey?: string | null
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

export const organizerApi = {
    getEvents: () =>
        request<ManagedEvent[]>('/api/events/managed'),

    getEvent: (eventId: string) =>
        request<ManagedEventDetails>(`/api/events/${eventId}/manage`),

    getParticipants: (eventId: string) =>
        request<EventParticipants>(`/api/events/${eventId}/participants`),

    createEvent: (data: EventRequest) =>
        request<ManagedEventDetails>('/api/events', {
            method: 'POST',
            body: JSON.stringify(data),
        }),

    updateEvent: (eventId: string, data: EventRequest, rowVersion: string) =>
        request<ManagedEventDetails>(`/api/events/${eventId}`, {
            method: 'PUT',
            body: JSON.stringify({ ...data, rowVersion }),
        }),

    uploadEventImage: async (eventId: string, file: File) => {
        const token = sessionStorage.getItem('accessToken')
        const formData = new FormData()

        formData.append('file', file)

        const response = await fetch(
            `${API_URL}/api/events/${eventId}/image`,
            {
                method: 'POST',
                credentials: 'include',
                headers: {
                    ...(token ? { Authorization: `Bearer ${token}` } : {}),
                },
                body: formData,
            },
        )

        if (!response.ok) {
            let message = 'خطا در آپلود تصویر'

            try {
                const error = await response.json()
                message = error.detail || error.title || error.message || message
            } catch {
                // پاسخ سرور JSON نیست
            }

            throw new Error(message)
        }

        return response.json() as Promise<{
            coverImageKey: string
            imageUrl: string
        }>
    },

    cancelEvent: (eventId: string, rowVersion: string) =>
        request<void>(`/api/events/${eventId}/cancel`, {
            method: 'POST',
            body: JSON.stringify({ rowVersion }),
        }),
}
