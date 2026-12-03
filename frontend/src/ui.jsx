const COLORS = ['#0ea5a4', '#6366f1', '#f97316', '#ec4899', '#22c55e', '#eab308', '#8b5cf6', '#ef4444']

export function Avatar({ name = '?', url, id = 0, size = 42, group = false }) {
  const style = { width: size, height: size, fontSize: size * 0.42 }
  if (url) return <img className="avatar" src={url} alt="" style={style} />
  return (
    <div className="avatar" style={{ ...style, background: COLORS[Math.abs(id) % COLORS.length] }}>
      {group ? '👥' : name.trim().charAt(0).toUpperCase()}
    </div>
  )
}

export function Flag({ code, languages }) {
  const l = languages.find((x) => x.code === code)
  return <span className="flag" title={l?.name ?? code}>{l?.flag ?? code}</span>
}

export function Modal({ title, onClose, children }) {
  return (
    <div className="modal-bg" onClick={onClose}>
      <div className="modal" onClick={(e) => e.stopPropagation()}>
        <div className="modal-head"><h3>{title}</h3><button className="ghost" onClick={onClose}>✕</button></div>
        <div className="modal-body">{children}</div>
      </div>
    </div>
  )
}
