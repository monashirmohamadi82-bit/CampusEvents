export function getApiBaseUrl() {
  return (
    import.meta.env.VITE_API_BASE_URL?.trim().replace(/\/+$/, '') ||
    (import.meta.env.DEV ? 'http://localhost:5290' : '')
  )
}
