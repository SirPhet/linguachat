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
  const data = await res.json()
  if (path.startsWith('/api/auth/')) rememberMyLanguage(data)
  if (path === '/api/translate' && data && !data.translatedText && body?.to) {
    data.translatedText = await browserTranslate(body.text, body.from ?? 'auto', body.to)
  } else {
    await fillTranslations(data)
  }
  return data
}

// ---------- แปลสำรองจาก browser ----------
// บางที่ (เช่น Render) บริการแปลฟรีไม่ยอมแปลให้ IP ของเซิร์ฟเวอร์ ข้อความที่เซิร์ฟเวอร์แปลไม่ได้
// จึงให้ browser ของผู้ใช้แปลเองด้วย Google Translate (ใช้ IP ของผู้ใช้) แล้วจำผลไว้
let myLanguage = null
const translateCache = new Map()
const SHARED_LANGUAGE = 'en' // ข้อความภาษาอังกฤษแสดงตามต้นฉบับ ไม่แปล (เหมือนฝั่งเซิร์ฟเวอร์)
const googleCode = (lang) => (lang === 'zh' ? 'zh-CN' : lang)

// เรียกเฉพาะคำตอบของ /api/auth/* (ข้อมูลของตัวเอง ไม่ใช่ของเพื่อน)
function rememberMyLanguage(data) {
  const lang = data?.user?.preferredLanguage ?? (data?.username && data?.preferredLanguage)
  if (lang) myLanguage = lang
}

async function browserTranslate(text, from, to) {
  if (!text || from === to) return null
  const key = `${from}|${to}|${text}`
  if (translateCache.has(key)) return translateCache.get(key)
  try {
    const res = await fetch(
      `https://translate.googleapis.com/translate_a/single?client=gtx&sl=${googleCode(from)}&tl=${googleCode(to)}&dt=t`,
      { method: 'POST', body: new URLSearchParams({ q: text }) })
    if (!res.ok) return null
    const j = await res.json()
    if (from === 'auto' && j[2] === SHARED_LANGUAGE) return null
    const out = (j[0] ?? []).map((seg) => seg?.[0] ?? '').join('').trim() || null
    if (out) translateCache.set(key, out)
    return out
  } catch {
    return null
  }
}

function collectMessages(data, out = [], depth = 0) {
  if (!data || typeof data !== 'object' || depth > 3) return out
  if (Array.isArray(data)) { data.forEach((x) => collectMessages(x, out, depth + 1)); return out }
  if ('sourceLanguage' in data && 'translatedText' in data && 'isUnsent' in data) out.push(data)
  else Object.values(data).forEach((v) => collectMessages(v, out, depth + 1))
  return out
}

async function fillTranslations(data) {
  const lang = myLanguage
  if (!lang) return
  const todo = collectMessages(data).filter((m) =>
    m.type === 'Text' && !m.isUnsent && m.content && !m.translatedText &&
    m.sourceLanguage !== lang && m.sourceLanguage !== SHARED_LANGUAGE)
  for (let i = 0; i < todo.length; i += 6) {
    await Promise.all(todo.slice(i, i + 6).map(async (m) => {
      const t = await browserTranslate(m.content, m.sourceLanguage, lang)
      if (t) { m.translatedText = t; m.translatedLanguage = lang }
    }))
  }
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
