import { useEffect, useMemo, useRef, useState } from 'react'
import { api, formatDay, formatTime, STICKERS, stickerEmoji, systemText } from './api.js'
import { Avatar, Flag, Modal } from './ui.jsx'

const POLL_MS = 2000

export default function ChatView({ conversationId, me, languages, friends, notify, onChanged, onBack, onLeft, onChangeLanguage }) {
  const [detail, setDetail] = useState(null)
  const [messages, setMessages] = useState([])
  const [readStates, setReadStates] = useState([])
  const [hasMore, setHasMore] = useState(false)
  const [showOriginal, setShowOriginal] = useState({})
  const [text, setText] = useState('')
  const [preview, setPreview] = useState(null)
  const [stickersOpen, setStickersOpen] = useState(false)
  const [modal, setModal] = useState(null) // 'members' | 'add'
  const [sending, setSending] = useState(false)

  const lastIdRef = useRef(0)
  const sinceRef = useRef(null)
  const lastReadSentRef = useRef(0)
  const bottomRef = useRef(null)
  const fileRef = useRef(null)
  const stickToBottom = useRef(true)

  const langOf = (code) => languages.find((l) => l.code === code)
  const otherLanguages = useMemo(() => [...new Set((detail?.members ?? [])
    .filter((m) => m.user.id !== me.id).map((m) => m.user.preferredLanguage))]
    .filter((l) => l !== me.preferredLanguage), [detail, me])

  // ---------- โหลดครั้งแรก ----------
  useEffect(() => {
    let cancelled = false
    ;(async () => {
      try {
        const [d, msgs] = await Promise.all([
          api(`/api/conversations/${conversationId}`),
          api(`/api/conversations/${conversationId}/messages?limit=50`),
        ])
        if (cancelled) return
        setDetail(d)
        setReadStates(d.members.map((m) => ({ userId: m.user.id, lastReadMessageId: m.lastReadMessageId })))
        setMessages(msgs)
        setHasMore(msgs.length === 50)
        lastIdRef.current = msgs.at(-1)?.id ?? 0
        sinceRef.current = new Date(Date.now() - 60_000).toISOString()
        markRead(msgs)
      } catch (e) { notify(e.message) }
    })()
    return () => { cancelled = true }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [conversationId])

  // ---------- Polling ข้อความใหม่ / unsend / อ่านแล้ว ----------
  useEffect(() => {
    if (!detail) return
    let busy = false
    const timer = setInterval(async () => {
      if (busy) return
      busy = true
      try {
        const qs = `afterId=${lastIdRef.current}` + (sinceRef.current ? `&since=${encodeURIComponent(sinceRef.current)}` : '')
        const u = await api(`/api/conversations/${conversationId}/messages/updates?${qs}`)
        sinceRef.current = u.serverTime
        setReadStates(u.readStates)
        if (u.messages.length || u.unsentIds.length) {
          setMessages((prev) => mergeMessages(prev, u.messages, u.unsentIds))
          if (u.messages.length) {
            lastIdRef.current = Math.max(lastIdRef.current, u.messages.at(-1).id)
            markRead(u.messages)
            if (u.messages.some((m) => m.type === 'System')) refreshDetail()
          }
          onChanged()
        }
      } catch { /* เครือข่ายหลุดชั่วคราว — ลองใหม่รอบหน้า */ } finally { busy = false }
    }, POLL_MS)
    return () => clearInterval(timer)
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [detail?.id, conversationId])

  // เลื่อนลงล่างสุดเมื่อมีข้อความใหม่ (ถ้าผู้ใช้อยู่ล่างสุดอยู่แล้ว)
  useEffect(() => {
    if (stickToBottom.current) bottomRef.current?.scrollIntoView({ block: 'end' })
  }, [messages])

  // ---------- ดูตัวอย่างคำแปลก่อนส่ง ----------
  useEffect(() => {
    const t = text.trim()
    // ภาษาของเพื่อนในห้อง (พิมพ์ภาษาอะไรก็ได้ ระบบเดาภาษาจากข้อความเอง)
    const to = (detail?.members ?? []).find((m) => m.user.id !== me.id)?.user.preferredLanguage
    if (!t || !to) { setPreview(null); return }
    const timer = setTimeout(async () => {
      try {
        const r = await api('/api/translate', { method: 'POST', body: { text: t, to } })
        setPreview(r.translatedText ? { to, text: r.translatedText } : null)
      } catch { setPreview(null) }
    }, 700)
    return () => clearTimeout(timer)
  }, [text, detail, me.id])

  function markRead(list) {
    const last = [...list].reverse().find((m) => m.sender.id !== me.id) ?? list.at(-1)
    if (!last || last.id <= lastReadSentRef.current) return
    lastReadSentRef.current = last.id
    api(`/api/conversations/${conversationId}/read`, { method: 'POST', body: { messageId: list.at(-1).id } })
      .then(onChanged).catch(() => {})
  }

  async function refreshDetail() {
    try { setDetail(await api(`/api/conversations/${conversationId}`)) } catch { /* ignore */ }
  }

  async function loadOlder() {
    const first = messages[0]; if (!first) return
    stickToBottom.current = false
    const older = await api(`/api/conversations/${conversationId}/messages?beforeId=${first.id}&limit=50`)
    setHasMore(older.length === 50)
    setMessages((prev) => [...older, ...prev])
  }

  async function send(type, content) {
    if (sending) return
    setSending(true)
    stickToBottom.current = true
    try {
      const m = await api(`/api/conversations/${conversationId}/messages`, { method: 'POST', body: { type, content } })
      setMessages((prev) => mergeMessages(prev, [m], []))
      lastIdRef.current = Math.max(lastIdRef.current, m.id)
      lastReadSentRef.current = Math.max(lastReadSentRef.current, m.id)
      if (type === 'Text') { setText(''); setPreview(null) }
      onChanged()
    } catch (e) { notify(e.message) } finally { setSending(false) }
  }

  async function sendImage(e) {
    const file = e.target.files?.[0]; e.target.value = ''
    if (!file) return
    const form = new FormData(); form.append('file', file)
    try {
      const { url } = await api('/api/uploads/image', { method: 'POST', form })
      await send('Image', url)
    } catch (err) { notify(err.message) }
  }

  async function unsend(m) {
    try {
      const updated = await api(`/api/messages/${m.id}`, { method: 'DELETE' })
      setMessages((prev) => prev.map((x) => (x.id === m.id ? updated : x)))
      onChanged()
    } catch (e) { notify(e.message) }
  }

  async function savePhrase(m) {
    try {
      await api('/api/phrases', { method: 'POST', body: {
        messageId: m.id, originalText: m.content, sourceLanguage: m.sourceLanguage,
        translatedText: m.translatedText, targetLanguage: m.translatedLanguage,
      } })
      notify('⭐ บันทึกลงสมุดคำศัพท์แล้ว')
    } catch (e) { notify(e.message) }
  }

  async function leave() {
    if (!confirm('ออกจากกลุ่มนี้?')) return
    try { await api(`/api/conversations/${conversationId}/members/me`, { method: 'DELETE' }); onLeft() } catch (e) { notify(e.message) }
  }

  function onScroll(e) {
    const el = e.currentTarget
    stickToBottom.current = el.scrollHeight - el.scrollTop - el.clientHeight < 80
  }

  if (!detail) return <div className="empty"><p className="muted">กำลังโหลดและแปลข้อความเป็น {langOf(me.preferredLanguage)?.flag} {langOf(me.preferredLanguage)?.name}…</p></div>

  const isGroup = detail.type === 'Group'
  const isAdmin = detail.members.find((m) => m.user.id === me.id)?.role === 'Admin'
  const others = detail.members.filter((m) => m.user.id !== me.id)
  const groupLangs = [...new Set(detail.members.map((m) => m.user.preferredLanguage))]

  return (
    <div className="chat">
      <header className="chat-head">
        <button className="ghost back" onClick={onBack}>‹</button>
        <Avatar name={detail.title} id={isGroup ? detail.id : others[0]?.user.id} url={isGroup ? null : others[0]?.user.avatarUrl} group={isGroup} size={38} />
        <div className="chat-title" onClick={() => setModal('members')}>
          <div className="li-title">{detail.title}</div>
          <div className="muted small-text">
            {isGroup ? `${detail.members.length} คน · ` : ''}
            {groupLangs.map((c) => langOf(c)?.flag).join(' ')}
            {otherLanguages.length > 0 ? ' · แปลอัตโนมัติ' : ''}
          </div>
        </div>
        <label className="read-as" title="เปลี่ยนแล้วทุกข้อความในแชทจะแสดงเป็นภาษานี้">
          <span className="muted small-text">อ่านเป็น</span>
          <select value={me.preferredLanguage} onChange={(e) => onChangeLanguage(e.target.value)}>
            {languages.map((l) => <option key={l.code} value={l.code}>{l.flag} {l.name}</option>)}
          </select>
        </label>
        {isGroup && isAdmin && <button className="small" onClick={() => setModal('add')}>＋ เพิ่มสมาชิก</button>}
        {isGroup && <button className="small ghost" onClick={leave}>ออกจากกลุ่ม</button>}
      </header>

      <div className="messages" onScroll={onScroll}>
        {hasMore && <button className="small load-older" onClick={loadOlder}>โหลดข้อความก่อนหน้า</button>}
        {messages.map((m, i) => {
          const prev = messages[i - 1]
          const newDay = !prev || new Date(prev.sentAt).toDateString() !== new Date(m.sentAt).toDateString()
          return (
            <div key={m.id}>
              {newDay && <div className="day">{formatDay(m.sentAt)}</div>}
              <MessageRow m={m} me={me} isGroup={isGroup} readStates={readStates} languages={languages}
                showOriginal={!!showOriginal[m.id]}
                toggleOriginal={() => setShowOriginal((s) => ({ ...s, [m.id]: !s[m.id] }))}
                onUnsend={() => unsend(m)} onSave={() => savePhrase(m)} />
            </div>
          )
        })}
        <div ref={bottomRef} />
      </div>

      {stickersOpen && (
        <div className="stickers">
          {STICKERS.map((s) => (
            <button key={s.code} onClick={() => { setStickersOpen(false); send('Sticker', s.code) }}>{s.emoji}</button>
          ))}
        </div>
      )}

      {preview && (
        <div className="preview">
          👀 เพื่อน {langOf(preview.to)?.flag} จะเห็นว่า: <b>{preview.text}</b>
        </div>
      )}
      <form className="composer" onSubmit={(e) => { e.preventDefault(); if (text.trim()) send('Text', text) }}>
        <button type="button" className="ghost icon" title="ส่งรูป" onClick={() => fileRef.current?.click()}>🖼️</button>
        <input ref={fileRef} type="file" accept="image/*" hidden onChange={sendImage} />
        <button type="button" className={`ghost icon ${stickersOpen ? 'on' : ''}`} title="สติกเกอร์" onClick={() => setStickersOpen((o) => !o)}>😊</button>
        <textarea rows={1} value={text} placeholder="พิมพ์ข้อความ… ภาษาอะไรก็ได้"
          onChange={(e) => setText(e.target.value)}
          onKeyDown={(e) => {
            if (e.key === 'Enter' && !e.shiftKey && !e.nativeEvent.isComposing) {
              e.preventDefault(); if (text.trim()) send('Text', text)
            }
          }} />
        <button className="primary send" disabled={!text.trim() || sending}>ส่ง</button>
      </form>

      {modal === 'members' && (
        <Modal title={`สมาชิก (${detail.members.length})`} onClose={() => setModal(null)}>
          <ul className="list compact">
            {detail.members.map((m) => (
              <li key={m.user.id}>
                <Avatar name={m.user.displayName} url={m.user.avatarUrl} id={m.user.id} />
                <div className="li-main">
                  <div className="li-title">{m.user.displayName}{m.user.id === me.id && ' (คุณ)'} {m.role === 'Admin' && isGroup && <span className="tag">แอดมิน</span>}</div>
                  <div className="muted">อ่านเป็น <Flag code={m.user.preferredLanguage} languages={languages} /> {langOf(m.user.preferredLanguage)?.name}</div>
                </div>
              </li>
            ))}
          </ul>
        </Modal>
      )}
      {modal === 'add' && (
        <AddMembersModal friends={friends.filter((f) => !detail.members.some((m) => m.user.id === f.id))}
          languages={languages} onClose={() => setModal(null)}
          onAdd={async (ids) => {
            try {
              setDetail(await api(`/api/conversations/${conversationId}/members`, { method: 'POST', body: { userIds: ids } }))
              setModal(null)
            } catch (e) { notify(e.message) }
          }} />
      )}
    </div>
  )
}

function mergeMessages(prev, incoming, unsentIds) {
  const byId = new Map(prev.map((m) => [m.id, m]))
  for (const m of incoming) byId.set(m.id, m)
  for (const id of unsentIds) {
    const m = byId.get(id)
    if (m) byId.set(id, { ...m, isUnsent: true, content: null, translatedText: null, canUnsend: false })
  }
  return [...byId.values()].sort((a, b) => a.id - b.id)
}

function MessageRow({ m, me, isGroup, readStates, languages, showOriginal, toggleOriginal, onUnsend, onSave }) {
  if (m.type === 'System') return <div className="system">{systemText(m)}</div>

  const mine = m.sender.id === me.id
  const lang = languages.find((l) => l.code === m.sourceLanguage)
  const readers = readStates.filter((r) => r.userId !== me.id && (r.lastReadMessageId ?? 0) >= m.id).length

  let body
  if (m.isUnsent) body = <div className="bubble unsent">{mine ? 'คุณยกเลิกข้อความแล้ว' : 'ข้อความถูกยกเลิกแล้ว'}</div>
  else if (m.type === 'Sticker') body = <div className="sticker">{stickerEmoji(m.content)}</div>
  else if (m.type === 'Image') body = <a href={m.content} target="_blank" rel="noreferrer"><img className="msg-img" src={m.content} alt="รูปภาพ" /></a>
  else if (m.translatedText) {
    body = (
      <div className="bubble">
        <div>{showOriginal ? m.content : m.translatedText}</div>
        <button className="tr-note" onClick={toggleOriginal}>
          {showOriginal ? '🔁 ดูคำแปล' : `${lang?.flag ?? ''} แปลจาก ${lang?.name ?? m.sourceLanguage} · ดูต้นฉบับ`}
        </button>
      </div>
    )
  } else body = <div className="bubble">{m.content}</div>

  return (
    <div className={`msg ${mine ? 'mine' : 'other'}`}>
      {!mine && <Avatar name={m.sender.displayName} url={m.sender.avatarUrl} id={m.sender.id} size={32} />}
      <div className="msg-col">
        {!mine && isGroup && <div className="sender">{m.sender.displayName}</div>}
        <div className="msg-line">
          {body}
          <div className="msg-meta">
            {mine && readers > 0 && <span>{isGroup ? `อ่านแล้ว ${readers}` : 'อ่านแล้ว'}</span>}
            <span>{formatTime(m.sentAt)}</span>
          </div>
          <div className="msg-actions">
            {!mine && m.translatedText && !m.isUnsent && <button title="บันทึกคำศัพท์" onClick={onSave}>⭐</button>}
            {m.canUnsend && <button title="ยกเลิกข้อความ (Unsend)" onClick={onUnsend}>↩️</button>}
          </div>
        </div>
      </div>
    </div>
  )
}

function AddMembersModal({ friends, languages, onClose, onAdd }) {
  const [picked, setPicked] = useState([])
  const toggle = (id) => setPicked((p) => (p.includes(id) ? p.filter((x) => x !== id) : [...p, id]))
  return (
    <Modal title="เพิ่มสมาชิก" onClose={onClose}>
      {friends.length === 0 && <div className="hint">เพื่อนทุกคนอยู่ในกลุ่มแล้ว</div>}
      <ul className="list compact pick">
        {friends.map((f) => (
          <li key={f.id} onClick={() => toggle(f.id)} className={picked.includes(f.id) ? 'picked' : ''}>
            <input type="checkbox" readOnly checked={picked.includes(f.id)} />
            <Avatar name={f.displayName} url={f.avatarUrl} id={f.id} />
            <div className="li-main"><div className="li-title">{f.displayName} <Flag code={f.preferredLanguage} languages={languages} /></div></div>
          </li>
        ))}
      </ul>
      <button className="primary" disabled={picked.length === 0} onClick={() => onAdd(picked)}>เพิ่ม {picked.length} คน</button>
    </Modal>
  )
}
