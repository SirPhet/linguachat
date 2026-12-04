import { useCallback, useEffect, useState } from 'react'
import { api, clearToken, getToken, setToken, systemText } from './api.js'
import ChatView from './ChatView.jsx'
import { Avatar, Flag, Modal } from './ui.jsx'

export default function App() {
  const [me, setMe] = useState(null)
  const [languages, setLanguages] = useState([])
  const [loading, setLoading] = useState(!!getToken())

  useEffect(() => {
    api('/api/languages').then(setLanguages).catch(() => {})
    if (getToken()) {
      api('/api/auth/me').then(setMe).catch(() => clearToken()).finally(() => setLoading(false))
    }
    const onLogout = () => setMe(null)
    window.addEventListener('linguachat-logout', onLogout)
    return () => window.removeEventListener('linguachat-logout', onLogout)
  }, [])

  if (loading) return <div className="splash">🌏</div>
  if (!me) return <AuthScreen languages={languages} onAuth={(res) => { setToken(res.token); setMe(res.user) }} />
  return <Main me={me} setMe={setMe} languages={languages} onLogout={() => { clearToken(); setMe(null) }} />
}

// ===================== สมัคร / เข้าสู่ระบบ =====================
function AuthScreen({ languages, onAuth }) {
  const [mode, setMode] = useState('login')
  const [form, setForm] = useState({ username: '', displayName: '', password: '', preferredLanguage: 'th' })
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const set = (k) => (e) => setForm({ ...form, [k]: e.target.value })

  async function submit(e) {
    e.preventDefault()
    setBusy(true); setError('')
    try {
      const res = mode === 'login'
        ? await api('/api/auth/login', { method: 'POST', body: { username: form.username, password: form.password } })
        : await api('/api/auth/register', { method: 'POST', body: form })
      onAuth(res)
    } catch (err) { setError(err.message) } finally { setBusy(false) }
  }

  return (
    <div className="auth">
      <div className="auth-hero">
        <div className="logo">🌏 LinguaChat</div>
        <h1>คุยคนละภาษา<br />แต่เข้าใจกันทุกคำ</h1>
        <p>คุณพิมพ์ภาษาไทย เพื่อนญี่ปุ่นอ่านเป็นภาษาญี่ปุ่น เพื่อนเกาหลีอ่านเป็นภาษาเกาหลี ระบบแปลให้อัตโนมัติทุกข้อความ</p>
        <div className="hero-demo">
          <div className="bubble other"><small>🇯🇵 แปลจาก 日本語</small>สวัสดี วันนี้ว่างไหม?</div>
          <div className="bubble mine">ว่างสิ ไปกินราเมงกัน! 🍜</div>
        </div>
      </div>
      <form className="auth-card" onSubmit={submit}>
        <div className="seg">
          <button type="button" className={mode === 'login' ? 'on' : ''} onClick={() => setMode('login')}>เข้าสู่ระบบ</button>
          <button type="button" className={mode === 'register' ? 'on' : ''} onClick={() => setMode('register')}>สมัครสมาชิก</button>
        </div>
        <label>Username<input value={form.username} onChange={set('username')} autoComplete="username" required /></label>
        {mode === 'register' && (
          <label>ชื่อที่แสดง<input value={form.displayName} onChange={set('displayName')} required /></label>
        )}
        <label>รหัสผ่าน<input type="password" value={form.password} onChange={set('password')}
          autoComplete={mode === 'login' ? 'current-password' : 'new-password'} required /></label>
        {mode === 'register' && (
          <label>ภาษาที่ฉันใช้
            <select value={form.preferredLanguage} onChange={set('preferredLanguage')}>
              {languages.map((l) => <option key={l.code} value={l.code}>{l.flag} {l.name}</option>)}
            </select>
          </label>
        )}
        {error && <div className="error">{error}</div>}
        <button className="primary" disabled={busy}>{busy ? 'กำลังดำเนินการ…' : mode === 'login' ? 'เข้าสู่ระบบ' : 'สร้างบัญชี'}</button>
      </form>
    </div>
  )
}

// ===================== หน้าหลัก =====================
function Main({ me, setMe, languages, onLogout }) {
  const [tab, setTab] = useState('chats')
  const [conversations, setConversations] = useState([])
  const [activeId, setActiveId] = useState(null)
  const [friends, setFriends] = useState([])
  const [requests, setRequests] = useState({ incoming: [], outgoing: [] })
  const [toast, setToast] = useState('')

  const notify = useCallback((msg) => { setToast(msg); setTimeout(() => setToast(''), 2500) }, [])
  const refreshConversations = useCallback(() => api('/api/conversations').then(setConversations).catch(() => {}), [])
  const refreshFriends = useCallback(() => Promise.all([
    api('/api/friends').then(setFriends),
    api('/api/friends/requests').then(setRequests),
  ]).catch(() => {}), [])

  useEffect(() => {
    refreshConversations(); refreshFriends()
    const a = setInterval(refreshConversations, 4000)
    const b = setInterval(refreshFriends, 8000)
    return () => { clearInterval(a); clearInterval(b) }
  }, [refreshConversations, refreshFriends, me.preferredLanguage])

  async function openDirect(friendId) {
    try {
      const c = await api('/api/conversations/direct', { method: 'POST', body: { friendUserId: friendId } })
      await refreshConversations()
      setActiveId(c.id); setTab('chats')
    } catch (e) { notify(e.message) }
  }

  async function changeLanguage(code) {
    try {
      const u = await api('/api/auth/me', { method: 'PUT', body: { preferredLanguage: code } })
      setMe(u)
      const l = languages.find((x) => x.code === code)
      notify(`ข้อความทั้งหมด รวมข้อความเก่า จะแสดงเป็น ${l?.flag ?? ''} ${l?.name ?? code} (ภาษาอังกฤษแสดงตามต้นฉบับ)`)
    } catch (e) { notify(e.message) }
  }

  const unreadTotal = conversations.reduce((s, c) => s + c.unreadCount, 0)

  return (
    <div className={`app ${activeId ? 'has-active' : ''}`}>
      <aside className="sidebar">
        <header className="side-head">
          <div className="logo">🌏 LinguaChat</div>
          <select className="lang-quick" value={me.preferredLanguage} onChange={(e) => changeLanguage(e.target.value)} title="ภาษาที่ฉันอ่าน">
            {languages.map((l) => <option key={l.code} value={l.code}>{l.flag} {l.name}</option>)}
          </select>
        </header>
        <nav className="tabs">
          <button className={tab === 'chats' ? 'on' : ''} onClick={() => setTab('chats')}>💬 แชท{unreadTotal > 0 && <span className="badge">{unreadTotal}</span>}</button>
          <button className={tab === 'friends' ? 'on' : ''} onClick={() => setTab('friends')}>👥 เพื่อน{requests.incoming.length > 0 && <span className="badge">{requests.incoming.length}</span>}</button>
          <button className={tab === 'phrases' ? 'on' : ''} onClick={() => setTab('phrases')}>⭐ คำศัพท์</button>
          <button className={tab === 'profile' ? 'on' : ''} onClick={() => setTab('profile')}>⚙️ ฉัน</button>
        </nav>
        <div className="side-body">
          {tab === 'chats' && <ChatList conversations={conversations} activeId={activeId} onOpen={setActiveId} meId={me.id} />}
          {tab === 'friends' && <FriendsPanel me={me} friends={friends} requests={requests} languages={languages}
            refresh={refreshFriends} onChat={openDirect} notify={notify}
            onGroupCreated={async (id) => { await refreshConversations(); setActiveId(id); setTab('chats') }} />}
          {tab === 'phrases' && <Phrasebook languages={languages} notify={notify} />}
          {tab === 'profile' && <Profile me={me} setMe={setMe} languages={languages} onChangeLanguage={changeLanguage} onLogout={onLogout} notify={notify} />}
        </div>
      </aside>

      <main className="chat-pane">
        {activeId ? (
          <ChatView key={`${activeId}-${me.preferredLanguage}`} conversationId={activeId} me={me} languages={languages}
            friends={friends} notify={notify} onChanged={refreshConversations} onChangeLanguage={changeLanguage}
            onBack={() => setActiveId(null)} onLeft={() => { setActiveId(null); refreshConversations() }} />
        ) : (
          <div className="empty">
            <div className="empty-icon">🌏💬</div>
            <h2>เลือกแชทเพื่อเริ่มคุย</h2>
            <p>ทุกข้อความจะถูกแปลเป็น <b>{languages.find((l) => l.code === me.preferredLanguage)?.name ?? me.preferredLanguage}</b> ให้อัตโนมัติ</p>
          </div>
        )}
      </main>
      {toast && <div className="toast">{toast}</div>}
    </div>
  )
}

function previewText(m, meId) {
  if (!m) return 'ยังไม่มีข้อความ'
  const who = m.sender.id === meId ? 'คุณ: ' : ''
  if (m.isUnsent) return `${who}ยกเลิกข้อความแล้ว`
  if (m.type === 'Image') return `${who}📷 รูปภาพ`
  if (m.type === 'Sticker') return `${who}สติกเกอร์`
  if (m.type === 'System') return systemText(m)
  return who + (m.translatedText ?? m.content)
}

function ChatList({ conversations, activeId, onOpen, meId }) {
  if (conversations.length === 0)
    return <div className="hint">ยังไม่มีแชท ไปที่แท็บ <b>👥 เพื่อน</b> เพื่อเพิ่มเพื่อนและเริ่มคุย</div>
  return (
    <ul className="list">
      {conversations.map((c) => (
        <li key={c.id} className={c.id === activeId ? 'active' : ''} onClick={() => onOpen(c.id)}>
          <Avatar name={c.title} url={c.avatarUrl} id={c.otherUserId ?? c.id} group={c.type === 'Group'} />
          <div className="li-main">
            <div className="li-top">
              <span className="li-title">{c.title}{c.type === 'Group' && <span className="muted"> ({c.memberCount})</span>}</span>
              {c.lastMessage && <span className="li-time">{new Date(c.lastMessage.sentAt).toLocaleTimeString('th-TH', { hour: '2-digit', minute: '2-digit' })}</span>}
            </div>
            <div className="li-sub">
              <span className="li-preview">{previewText(c.lastMessage, meId)}</span>
              {c.unreadCount > 0 && <span className="badge">{c.unreadCount}</span>}
            </div>
          </div>
        </li>
      ))}
    </ul>
  )
}

// ===================== เพื่อน =====================
function FriendsPanel({ friends, requests, languages, refresh, onChat, notify, onGroupCreated }) {
  const [q, setQ] = useState('')
  const [results, setResults] = useState([])
  const [groupOpen, setGroupOpen] = useState(false)
  const flagOf = (code) => languages.find((l) => l.code === code)?.flag ?? ''

  useEffect(() => {
    if (!q.trim()) { setResults([]); return }
    const t = setTimeout(() => api(`/api/users/search?q=${encodeURIComponent(q)}`).then(setResults).catch(() => {}), 300)
    return () => clearTimeout(t)
  }, [q])

  async function act(fn, okMsg) {
    try {
      await fn(); if (okMsg) notify(okMsg)
      await refresh()
      if (q.trim()) setResults(await api(`/api/users/search?q=${encodeURIComponent(q)}`))
    } catch (e) { notify(e.message) }
  }
  const sendRequest = (username) => act(() => api('/api/friends/requests', { method: 'POST', body: { username } }), 'ส่งคำขอเป็นเพื่อนแล้ว')

  return (
    <div className="panel">
      <input className="search" placeholder="🔍 ค้นหาด้วย username หรือชื่อ" value={q} onChange={(e) => setQ(e.target.value)} />
      {results.length > 0 && (
        <ul className="list compact">
          {results.map(({ user, relation }) => (
            <li key={user.id}>
              <Avatar name={user.displayName} url={user.avatarUrl} id={user.id} />
              <div className="li-main"><div className="li-title">{user.displayName} <Flag code={user.preferredLanguage} languages={languages} /></div><div className="muted">@{user.username}</div></div>
              {relation === 'none' && <button className="small primary" onClick={() => sendRequest(user.username)}>เพิ่มเพื่อน</button>}
              {relation === 'outgoing' && <span className="muted">รอตอบรับ</span>}
              {relation === 'incoming' && <button className="small primary" onClick={() => sendRequest(user.username)}>ตอบรับ</button>}
              {relation === 'friend' && <button className="small" onClick={() => onChat(user.id)}>แชท</button>}
            </li>
          ))}
        </ul>
      )}
      {q.trim() && results.length === 0 && <div className="hint">ไม่พบผู้ใช้</div>}

      {requests.incoming.length > 0 && <>
        <h4>คำขอเป็นเพื่อน ({requests.incoming.length})</h4>
        <ul className="list compact">
          {requests.incoming.map((r) => (
            <li key={r.id}>
              <Avatar name={r.from.displayName} url={r.from.avatarUrl} id={r.from.id} />
              <div className="li-main"><div className="li-title">{r.from.displayName} {flagOf(r.from.preferredLanguage)}</div><div className="muted">@{r.from.username}</div></div>
              <button className="small primary" onClick={() => act(() => api(`/api/friends/requests/${r.id}/accept`, { method: 'POST' }), 'เป็นเพื่อนกันแล้ว 🎉')}>ตอบรับ</button>
              <button className="small" onClick={() => act(() => api(`/api/friends/requests/${r.id}/decline`, { method: 'POST' }))}>ปฏิเสธ</button>
            </li>
          ))}
        </ul>
      </>}

      {requests.outgoing.length > 0 && <>
        <h4>รอตอบรับ</h4>
        <ul className="list compact">
          {requests.outgoing.map((r) => (
            <li key={r.id}>
              <Avatar name={r.to.displayName} url={r.to.avatarUrl} id={r.to.id} />
              <div className="li-main"><div className="li-title">{r.to.displayName}</div><div className="muted">@{r.to.username}</div></div>
              <button className="small" onClick={() => act(() => api(`/api/friends/requests/${r.id}`, { method: 'DELETE' }))}>ยกเลิก</button>
            </li>
          ))}
        </ul>
      </>}

      <div className="row-between">
        <h4>เพื่อน ({friends.length})</h4>
        {friends.length > 0 && <button className="small" onClick={() => setGroupOpen(true)}>＋ สร้างกลุ่ม</button>}
      </div>
      {friends.length === 0 && <div className="hint">ยังไม่มีเพื่อน ลองค้นหาด้วย username ด้านบน</div>}
      <ul className="list compact">
        {friends.map((f) => (
          <li key={f.id} onClick={() => onChat(f.id)}>
            <Avatar name={f.displayName} url={f.avatarUrl} id={f.id} />
            <div className="li-main"><div className="li-title">{f.displayName} <Flag code={f.preferredLanguage} languages={languages} /></div><div className="muted">@{f.username}</div></div>
            <button className="small ghost" title="ลบเพื่อน" onClick={(e) => {
              e.stopPropagation()
              if (confirm(`ลบ ${f.displayName} ออกจากเพื่อน?`)) act(() => api(`/api/friends/${f.id}`, { method: 'DELETE' }), 'ลบเพื่อนแล้ว')
            }}>✕</button>
          </li>
        ))}
      </ul>
      {groupOpen && <CreateGroupModal friends={friends} languages={languages} onClose={() => setGroupOpen(false)} notify={notify}
        onCreated={(id) => { setGroupOpen(false); onGroupCreated(id) }} />}
    </div>
  )
}

function CreateGroupModal({ friends, languages, onClose, onCreated, notify }) {
  const [name, setName] = useState('')
  const [picked, setPicked] = useState([])
  const toggle = (id) => setPicked((p) => (p.includes(id) ? p.filter((x) => x !== id) : [...p, id]))
  async function create() {
    try {
      const c = await api('/api/conversations/group', { method: 'POST', body: { name, memberIds: picked } })
      onCreated(c.id)
    } catch (e) { notify(e.message) }
  }
  return (
    <Modal title="สร้างกลุ่มใหม่" onClose={onClose}>
      <input placeholder="ชื่อกลุ่ม" value={name} onChange={(e) => setName(e.target.value)} />
      <ul className="list compact pick">
        {friends.map((f) => (
          <li key={f.id} onClick={() => toggle(f.id)} className={picked.includes(f.id) ? 'picked' : ''}>
            <input type="checkbox" readOnly checked={picked.includes(f.id)} />
            <Avatar name={f.displayName} url={f.avatarUrl} id={f.id} />
            <div className="li-main"><div className="li-title">{f.displayName} <Flag code={f.preferredLanguage} languages={languages} /></div></div>
          </li>
        ))}
      </ul>
      <button className="primary" disabled={!name.trim() || picked.length === 0} onClick={create}>สร้างกลุ่ม ({picked.length + 1} คน)</button>
    </Modal>
  )
}

// ===================== สมุดคำศัพท์ =====================
function Phrasebook({ languages, notify }) {
  const [items, setItems] = useState(null)
  const load = useCallback(() => api('/api/phrases').then(setItems).catch(() => setItems([])), [])
  useEffect(() => { load() }, [load])
  const flag = (c) => languages.find((l) => l.code === c)?.flag ?? c
  if (!items) return <div className="hint">กำลังโหลด…</div>
  if (items.length === 0) return <div className="hint">ยังไม่มีคำศัพท์ที่บันทึกไว้<br />กด <b>⭐</b> บนข้อความของเพื่อนที่ถูกแปล เพื่อเก็บไว้ฝึกภาษา</div>
  return (
    <div className="panel">
      {items.map((p) => (
        <div key={p.id} className="phrase">
          <div className="phrase-orig">{flag(p.sourceLanguage)} {p.originalText}</div>
          <div className="phrase-tr">{flag(p.targetLanguage)} {p.translatedText}</div>
          <button className="small ghost" onClick={async () => {
            try { await api(`/api/phrases/${p.id}`, { method: 'DELETE' }); load() } catch (e) { notify(e.message) }
          }}>ลบ</button>
        </div>
      ))}
    </div>
  )
}

// ===================== โปรไฟล์ =====================
function Profile({ me, setMe, languages, onChangeLanguage, onLogout, notify }) {
  const [version, setVersion] = useState(null)
  useEffect(() => { api('/api/version').then(setVersion).catch(() => {}) }, [])
  const [name, setName] = useState(me.displayName)
  async function saveName() {
    try { setMe(await api('/api/auth/me', { method: 'PUT', body: { displayName: name } })); notify('บันทึกแล้ว') } catch (e) { notify(e.message) }
  }
  async function uploadAvatar(e) {
    const file = e.target.files?.[0]; if (!file) return
    const form = new FormData(); form.append('file', file)
    try {
      const { url } = await api('/api/uploads/image', { method: 'POST', form })
      setMe(await api('/api/auth/me', { method: 'PUT', body: { avatarUrl: url } }))
    } catch (err) { notify(err.message) }
  }
  return (
    <div className="panel profile">
      <label className="avatar-upload">
        <Avatar name={me.displayName} url={me.avatarUrl} id={me.id} size={84} />
        <span>เปลี่ยนรูป</span>
        <input type="file" accept="image/*" hidden onChange={uploadAvatar} />
      </label>
      <div className="muted center">@{me.username}</div>
      <label>ชื่อที่แสดง
        <div className="row"><input value={name} onChange={(e) => setName(e.target.value)} /><button className="small" onClick={saveName}>บันทึก</button></div>
      </label>
      <label>ภาษาที่ฉันอ่าน
        <select value={me.preferredLanguage} onChange={(e) => onChangeLanguage(e.target.value)}>
          {languages.map((l) => <option key={l.code} value={l.code}>{l.flag} {l.name}</option>)}
        </select>
      </label>
      <p className="muted small-text">ทุกข้อความในแชทจะแสดงเป็นภาษานี้ ส่วนเวลาพิมพ์ ใช้ภาษาอะไรก็ได้ ระบบดูจากตัวอักษรเองว่าเป็นภาษาอะไร</p>
      <button className="danger" onClick={onLogout}>ออกจากระบบ</button>
      {version && <p className="muted center small-text">LinguaChat เวอร์ชัน {version.version} · {version.commit}</p>}
    </div>
  )
}
