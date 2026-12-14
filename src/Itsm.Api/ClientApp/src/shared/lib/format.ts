import { getLocale, hourCycleFor } from "./locale"

// 날짜·시간 표시. 서버 시각은 UTC("...Z")로 오고, new Date()가 브라우저(OS) 시간대로 바꿔 보여준다.
// 형식과 문구는 getLocale()(= <html lang>)을 따르는 Intl API로 만든다 — 한국어 화면이면 "3시간 전 / 12. 07. 21:22",
// 영어면 "3 hours ago / 12/07, 09:22 PM". 하드코딩한 한국어 문구나 "MM.DD" 조립을 여기 다시 넣지 말 것.

/** "방금 전 / 12분 전 / 3시간 전 / 어제 / 2일 전", 7일 이상은 날짜. */
export function formatRelativeTime(iso: string, now: Date = new Date()): string {
  const rtf = new Intl.RelativeTimeFormat(getLocale(), { numeric: "auto" })
  const diffMin = Math.floor((now.getTime() - new Date(iso).getTime()) / 60_000)

  if (diffMin < 1) return rtf.format(0, "second") // "지금" / "now"
  if (diffMin < 60) return rtf.format(-diffMin, "minute")

  const diffHour = Math.floor(diffMin / 60)
  if (diffHour < 24) return rtf.format(-diffHour, "hour")

  const diffDay = Math.floor(diffHour / 24)
  if (diffDay < 7) return rtf.format(-diffDay, "day") // -1은 "어제" / "yesterday"

  return formatDate(iso)
}

/** 월·일만 — "12. 07." / "12/07". */
export function formatShortDate(iso: string): string {
  return new Intl.DateTimeFormat(getLocale(), { month: "2-digit", day: "2-digit" }).format(new Date(iso))
}

/** 월·일 + 시각 (타임라인·상세 정보용) — "12. 07. 21:22" / "12/07, 09:22 PM". */
export function formatDateTime(iso: string): string {
  const locale = getLocale()
  return new Intl.DateTimeFormat(locale, {
    month: "2-digit",
    day: "2-digit",
    hour: "2-digit",
    minute: "2-digit",
    hourCycle: hourCycleFor(locale),
  }).format(new Date(iso))
}

/** 연·월·일 — "2026. 12. 07." / "12/07/2026". */
export function formatDate(iso: string): string {
  return new Intl.DateTimeFormat(getLocale(), { year: "numeric", month: "2-digit", day: "2-digit" }).format(
    new Date(iso),
  )
}

/** SLA 정지 누적 시간(분)을 "1일 6시간" / "1 day 6 hours" 형태로. */
export function formatPausedDuration(minutes: number): string {
  const locale = getLocale()
  const unit = (u: "day" | "hour", n: number) =>
    new Intl.NumberFormat(locale, { style: "unit", unit: u, unitDisplay: "long" }).format(n)

  const totalHours = Math.floor(minutes / 60)
  const days = Math.floor(totalHours / 24)
  const hours = totalHours % 24

  if (days === 0 && hours === 0) {
    // "미만"은 Intl로 만들 수 없는 문구라 다국어 메시지(i18n)가 붙으면 그쪽으로 옮길 것.
    return locale.toLowerCase().startsWith("ko") ? "1시간 미만" : `< ${unit("hour", 1)}`
  }
  const parts = [days > 0 && unit("day", days), hours > 0 && unit("hour", hours)].filter(Boolean) as string[]
  return new Intl.ListFormat(locale, { style: "narrow", type: "unit" }).format(parts)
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

/** 파일 크기 "512 byte / 12.3 kB / 4.5 MB"(단위 표기는 Intl). */
export function formatFileSize(bytes: number): string {
  const locale = getLocale()
  const units = ["byte", "kilobyte", "megabyte", "gigabyte"] as const
  let value = bytes
  let i = 0
  while (value >= 1024 && i < units.length - 1) {
    value /= 1024
    i++
  }
  return new Intl.NumberFormat(locale, {
    style: "unit",
    unit: units[i],
    unitDisplay: "short",
    maximumFractionDigits: i === 0 ? 0 : 1,
  }).format(value)
}
