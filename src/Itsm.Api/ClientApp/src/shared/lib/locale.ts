// 화면 표시 언어(로케일) — 날짜·숫자 형식(format.ts)이 이 값을 따른다.
//
// - 기준은 <html lang> 하나다. 화면 언어(shared/i18n)가 정해지거나 바뀌면 거기서 <html lang>을 같이 바꾸므로
//   날짜 형식도 함께 바뀐다(index.html의 lang="ko"는 첫 로딩 순간의 기본값일 뿐).
// - 로케일은 "형식"(12/07 vs 12. 07., 오전/오후 vs AM/PM, "3 hours ago" vs "3시간 전")만 정한다.
//   "몇 시로 보일지"(시간대)는 로케일과 무관하게 브라우저(OS) 시간대를 따른다 — 서버는 UTC("...Z")로 내려준다.

const FALLBACK_LOCALE = "ko-KR"

export function getLocale(): string {
  return (typeof document !== "undefined" && document.documentElement.lang) || FALLBACK_LOCALE
}

/** 로케일 기본값에서 바꾸고 싶은 표시 옵션. 한국어는 사내 관행대로 오전/오후 대신 24시간제. */
export function hourCycleFor(locale: string): Intl.DateTimeFormatOptions["hourCycle"] {
  return locale.toLowerCase().startsWith("ko") ? "h23" : undefined
}
