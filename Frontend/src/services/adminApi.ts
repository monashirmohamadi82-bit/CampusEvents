
import { getApiBaseUrl } from './api'

const API_URL = getApiBaseUrl()

export type UserRole = 'Student' | 'Organizer' | 'Admin' | 1 | 2 | 3
export type StudyLevel = 'Associate' | 'Bachelor' | 'Master' | 'Doctorate' | 1 | 2 | 3 | 4
export type AccountStatus = 'Active' | 'Inactive' | 1 | 2
export type AccountDeactivationReason = 'Self' | 'Admin' | 1 | 2
export interface User {
    id: string
    email: string
    role: UserRole
    firstName: string
    lastName: string
    emailConfirmed: boolean
    accountStatus: AccountStatus
    studentNumber?: string | null
    fieldOfStudy?: string | null
    studyLevel?: StudyLevel | null
    specialization?: string | null
}

export interface UserDetails extends User {
    firstName: string
    lastName: string
    emailConfirmed: boolean
    studentNumber?: string | null
    fieldOfStudy?: string | null
    studyLevel?: StudyLevel | null
    specialization?: string | null
    accountStatus: AccountStatus
    deactivationReason?: AccountDeactivationReason | null

}

export interface UpdateUserRequest {
    firstName: string
    lastName: string
    studentNumber?: string | null
    fieldOfStudy?: string | null
    studyLevel?: StudyLevel | null
    specialization?: string | null
}

export interface CreateOrganizerRequest {
    firstName: string
    lastName: string
    email: string
    initialPassword: string
}

export interface SetUserStatusRequest {
    isActive: boolean
}

export interface ChangeUserRoleRequest {
    role: UserRole
    studentNumber?: string | null
    fieldOfStudy?: string | null
    studyLevel?: StudyLevel | null
    specialization?: string | null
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

const adminApi = {
    getUsers: () =>
        request<User[]>('/api/admin/users'),

    getUser: (userId: string) =>
        request<UserDetails>(`/api/admin/users/${encodeURIComponent(userId)}`),

    updateUser: (userId: string, data: UpdateUserRequest) =>
        request<unknown>(
            `/api/admin/users/${encodeURIComponent(userId)}`,
            {
                method: 'PUT',
                body: JSON.stringify(data),
            },
        ),

    setUserStatus: (userId: string, data: SetUserStatusRequest) =>
        request<unknown>(
            `/api/admin/users/${encodeURIComponent(userId)}/status`,
            {
                method: 'PUT',
                body: JSON.stringify(data),
            },
        ),

    createOrganizer: (data: CreateOrganizerRequest) =>
        request<User>('/api/admin/users/organizers', {
            method: 'POST',
            body: JSON.stringify(data),
        }),

    changeUserRole: (userId: string, data: ChangeUserRoleRequest) =>
        request<User>(
            `/api/admin/users/${encodeURIComponent(userId)}/role`,
            {
                method: 'PUT',
                body: JSON.stringify(data),
            },
        ),
}

export default adminApi
