// 화면 표시 언어(로케일) — 날짜·숫자 형식(format.ts)이 이 값을 따른다.
//
// - 기준은 <html lang> 하나다. 지금은 index.html의 lang="ko"로 고정이고, 다국어 메시지(i18n)를 붙이면
//   언어를 바꿀 때 document.documentElement.lang을 같이 바꿔주기만 하면 날짜 형식도 함께 바뀐다
//   (react-i18next라면 i18n.on("languageChanged", lng => document.documentElement.lang = lng)).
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
