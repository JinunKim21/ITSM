/** 서버 AttachmentRules.MaxUrlLength / MaxNameLength와 같은 값. */
export const MAX_URL_LENGTH = 2000
export const MAX_NAME_LENGTH = 300

/** http/https 주소인지 — 서버 AttachmentRules.TryParseUrl과 같은 기준(서버도 다시 검사). */
export function isWebLink(raw: string): boolean {
  try {
    const url = new URL(raw.trim())
    return (url.protocol === "https:" || url.protocol === "http:") && !url.username && !url.password
  } catch {
    return false
  }
}

/** 어디로 가는 링크인지 보여 줄 사이트 주소. */
export function hostOf(url: string): string {
  try {
    return new URL(url).host
  } catch {
    return url
  }
}
