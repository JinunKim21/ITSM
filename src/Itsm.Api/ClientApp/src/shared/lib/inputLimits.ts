import { t } from "@/shared/i18n"

/** 입력 글자 수 제한 — 서버 Shared/InputLimits.cs와 같은 값이어야 한다. */
export const INPUT_LIMITS = {
  title: 300,
  description: 20_000,
  comment: 10_000,
  statusReason: 1_000,
} as const

/**
 * 제한을 넘었으면 안내 문구, 아니면 null. 저장 전에 불러 토스트 등으로 보여 준다.
 * 입력칸에 maxLength를 걸지 않는 이유: 긴 글을 붙여 넣으면 뒷부분이 말없이 잘려 나가서.
 */
export function tooLongMessage(label: string, value: string, max: number): string | null {
  const length = value.trim().length
  return length > max ? t("common.tooLong", { label, max: max.toLocaleString(), length: length.toLocaleString() }) : null
}
