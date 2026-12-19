import axios from 'axios'

export const TOKEN_KEY = 'token'

// One shared axios instance. Vite proxies /api to GameShelf.Server.
export const api = axios.create({
  baseURL: import.meta.env.VITE_API_URL || '/api',
})

api.interceptors.request.use((config) => {
  const token = localStorage.getItem(TOKEN_KEY)
  if (token) config.headers.Authorization = `Bearer ${token}`
  return config
})
