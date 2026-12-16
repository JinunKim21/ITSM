import i18n from "i18next"
import { initReactI18next } from "react-i18next"
import { en } from "./locales/en"
import { ko } from "./locales/ko"

// 화면 문구 다국어(i18n). 문구는 locales/ko.ts, locales/en.ts에 같은 키 구조로 둔다(키 모양이 다르면 컴파일 에러).
//
// - 쓰는 법: `import { t } from "@/shared/i18n"` 후 `t("board.empty")`, 값 끼우기 `t("board.total", { count })`.
//   언어를 바꾸면 main.tsx의 LanguageRoot가 앱 전체를 다시 그리므로 훅(useTranslation) 없이 t만 불러도 된다.
//   단, 모듈 최상단 상수에 t(...) 결과를 담아 두면 바뀌지 않는다 — 렌더 중에 부르거나 getter로 둘 것(enumMeta.ts 참고).
// - 언어 결정: 사용자가 고른 언어(서버 User.Locale → 이 PC localStorage) → 브라우저 언어(ko면 한국어, 그 외 영어).
// - 언어가 바뀌면 <html lang>도 바꾼다 → 날짜·숫자 형식(shared/lib/format.ts)이 따라간다.
// - 사람이 입력한 내용(티켓 제목·댓글 등)은 번역하지 않는다.

export const SUPPORTED_LANGUAGES = ["ko", "en"] as const
export type Language = (typeof SUPPORTED_LANGUAGES)[number]

/** 언어 선택 메뉴에 보이는 이름 — 각 언어의 자기 이름으로(어느 언어 화면에서든 찾을 수 있게). */
export const LANGUAGE_NAMES: Record<Language, string> = { ko: "한국어", en: "English" }

const STORAGE_KEY = "itsm.language"

export function isLanguage(value: unknown): value is Language {
  return typeof value === "string" && (SUPPORTED_LANGUAGES as readonly string[]).includes(value)
}

function detectLanguage(): Language {
  try {
    const stored = localStorage.getItem(STORAGE_KEY)
    if (isLanguage(stored)) return stored
  } catch {
    // localStorage를 못 쓰는 환경 — 브라우저 언어로
  }
  const browser = typeof navigator !== "undefined" ? (navigator.languages ?? [navigator.language]) : []
  return browser.some((l) => l?.toLowerCase().startsWith("ko")) ? "ko" : "en"
}

void i18n.use(initReactI18next).init({
  resources: { ko: { translation: ko }, en: { translation: en } },
  lng: detectLanguage(),
  fallbackLng: "ko",
  interpolation: { escapeValue: false }, // React가 이미 이스케이프한다
  returnNull: false,
})

function applyHtmlLang(lng: string) {
  if (typeof document !== "undefined") document.documentElement.lang = lng
}
applyHtmlLang(i18n.language)
i18n.on("languageChanged", applyHtmlLang)

export function getLanguage(): Language {
  return isLanguage(i18n.language) ? i18n.language : "ko"
}

/** 언어를 바꾸고 이 PC에 기억한다(서버 저장은 features/me의 useLanguage가 같이 한다). */
export function setLanguage(lng: Language) {
  try {
    localStorage.setItem(STORAGE_KEY, lng)
  } catch {
    // 무시
  }
  if (i18n.language !== lng) void i18n.changeLanguage(lng)
}

export const t = i18n.t.bind(i18n)
export { i18n }
