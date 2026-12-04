/** 목업의 "12분 전", "어제", "2일 전" 스타일 상대시간 포맷 (한글). */
export function formatRelativeTime(iso: string, now: Date = new Date()): string {
  const date = new Date(iso)
  const diffMs = now.getTime() - date.getTime()
  const diffMin = Math.floor(diffMs / 60_000)

  if (diffMin < 1) return "방금 전"
  if (diffMin < 60) return `${diffMin}분 전`

  const diffHour = Math.floor(diffMin / 60)
  if (diffHour < 24) return `${diffHour}시간 전`

  const diffDay = Math.floor(diffHour / 24)
  if (diffDay === 1) return "어제"
  if (diffDay < 7) return `${diffDay}일 전`

  return formatDate(iso)
}

/** "08.09" 같은 짧은 날짜 표기 (목업 스타일). */
export function formatShortDate(iso: string): string {
  const date = new Date(iso)
  const mm = String(date.getMonth() + 1).padStart(2, "0")
  const dd = String(date.getDate()).padStart(2, "0")
  return `${mm}.${dd}`
}

/** "08.09 14:03" 타임라인용 표기. */
export function formatDateTime(iso: string): string {
  const date = new Date(iso)
  const mm = String(date.getMonth() + 1).padStart(2, "0")
  const dd = String(date.getDate()).padStart(2, "0")
  const hh = String(date.getHours()).padStart(2, "0")
  const min = String(date.getMinutes()).padStart(2, "0")
  return `${mm}.${dd} ${hh}:${min}`
}

export function formatDate(iso: string): string {
  const date = new Date(iso)
  return date.toLocaleDateString("ko-KR", { year: "numeric", month: "2-digit", day: "2-digit" })
}

/** SLA 정지 누적 시간(분)을 "1일 6시간" 형태로. */
export function formatPausedDuration(minutes: number): string {
  const totalHours = Math.floor(minutes / 60)
  const days = Math.floor(totalHours / 24)
  const hours = totalHours % 24

  if (days === 0 && hours === 0) return "1시간 미만"
  if (days === 0) return `${hours}시간`
  if (hours === 0) return `${days}일`
  return `${days}일 ${hours}시간`
}

export function initials(name: string): string {
  return name.slice(0, 1)
}

const AVATAR_COLORS = ["#4FA8D8", "#7C93E8", "#C58AF0", "#4FD1C5", "#F0A857", "#5FBE79", "#E8615F"]

/** 목업의 avatarColor()와 동일한 해시 기반 색 배정 — 이 팔레트는 아바타 배경 전용이라
 * design-tokens.md의 상태/우선순위 토큰과는 별개 용도(사람 구분용 장식색)로 취급한다. */
export function avatarColor(name: string): string {
  let hash = 0
  for (const ch of name) hash += ch.charCodeAt(0)
  return AVATAR_COLORS[hash % AVATAR_COLORS.length]
}
