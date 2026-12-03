// Presentation Layer → เรียก REST API ของ Domain Layer (ASP.NET)
const TOKEN_KEY = 'linguachat_token'

export function getToken() {
  try { return localStorage.getItem(TOKEN_KEY) } catch { return null }
}
export function setToken(token) {
  try { localStorage.setItem(TOKEN_KEY, token) } catch { /* ignore */ }
}
export function clearToken() {
  try { localStorage.removeItem(TOKEN_KEY) } catch { /* ignore */ }
}

export async function api(path, { method = 'GET', body, form } = {}) {
  const headers = {}
  const token = getToken()
  if (token) headers.Authorization = `Bearer ${token}`
  let payload
  if (form) payload = form
  else if (body !== undefined) {
    headers['Content-Type'] = 'application/json'
    payload = JSON.stringify(body)
  }

  const res = await fetch(path, { method, headers, body: payload })
  if (res.status === 401 && token) {
    clearToken()
    window.dispatchEvent(new Event('linguachat-logout'))
  }
  if (!res.ok) {
    let message = `เกิดข้อผิดพลาด (${res.status})`
    try {
      const j = await res.json()
      if (j.errors) message = Object.values(j.errors).flat().join(', ')
      else if (j.title) message = j.title
    } catch { /* ignore */ }
    throw new Error(message)
  }
  if (res.status === 204) return null
  return res.json()
}

export const STICKERS = [
  { code: 'hello', emoji: '👋' }, { code: 'love', emoji: '🥰' }, { code: 'laugh', emoji: '🤣' },
  { code: 'cry', emoji: '😭' }, { code: 'ok', emoji: '👌' }, { code: 'thanks', emoji: '🙏' },
  { code: 'party', emoji: '🥳' }, { code: 'angry', emoji: '😤' }, { code: 'think', emoji: '🤔' },
  { code: 'sleep', emoji: '😴' }, { code: 'cat', emoji: '😻' }, { code: 'dog', emoji: '🐶' },
  { code: 'heart', emoji: '💖' }, { code: 'fire', emoji: '🔥' }, { code: 'clap', emoji: '👏' },
  { code: 'globe', emoji: '🌏' },
]
export const stickerEmoji = (code) => STICKERS.find((s) => s.code === code)?.emoji ?? '❓'

export function systemText(m) {
  const name = m.sender.displayName
  if (m.content === 'group_created') return `${name} สร้างกลุ่ม`
  if (m.content === 'member_left') return `${name} ออกจากกลุ่ม`
  if (m.content?.startsWith('members_added:')) return `${name} เพิ่ม ${m.content.slice(14)} เข้ากลุ่ม`
  return m.content
}

export function formatTime(iso) {
  return new Date(iso).toLocaleTimeString('th-TH', { hour: '2-digit', minute: '2-digit' })
}
export function formatDay(iso) {
  return new Date(iso).toLocaleDateString('th-TH', { weekday: 'short', day: 'numeric', month: 'short', year: 'numeric' })
}
