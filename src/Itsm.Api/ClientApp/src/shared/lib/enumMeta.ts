import type { PingPongReason, TicketPriority, TicketStatus, TicketType } from "@/shared/api/types"
import { t } from "@/shared/i18n"

// 상태/우선순위/유형/핑퐁 사유의 표시 라벨 + 상태 토큰 클래스 매핑 (여러 기능 공용 — 백엔드 Shared/EnumLabels.cs와 같은 역할).
// 라벨 문구는 다국어 파일(shared/i18n/locales, enums.*)에 있고, 여기서는 getter로 "읽는 순간의 언어"로 돌려준다
// (STATUS_META[s].label, TYPE_META[t] 같은 기존 사용처는 그대로).
// 색은 반드시 docs/design-tokens.md의 status-*/priority-* 토큰만 사용한다(임의 색 추가 금지).

// Tailwind는 소스에 "리터럴로" 등장하는 클래스명만 스캔해서 CSS를 생성하기 때문에
// `bg-status-${key}/10` 같은 동적 문자열 조합은 쓰지 않고, 상태별 클래스 문자열을 통째로 미리 나열해둔다.
export const STATUS_META: Record<
  TicketStatus,
  { label: string; badgeClass: string; textClass: string; dotClass: string }
> = {
  Received: {
    get label() {
      return t("enums.status.Received")
    },
    badgeClass: "bg-status-received/10 text-status-received",
    textClass: "text-status-received",
    dotClass: "bg-status-received",
  },
  Triage: {
    get label() {
      return t("enums.status.Triage")
    },
    badgeClass: "bg-status-triage/10 text-status-triage",
    textClass: "text-status-triage",
    dotClass: "bg-status-triage",
  },
  InProgress: {
    get label() {
      return t("enums.status.InProgress")
    },
    badgeClass: "bg-status-progress/10 text-status-progress",
    textClass: "text-status-progress",
    dotClass: "bg-status-progress",
  },
  Resolved: {
    get label() {
      return t("enums.status.Resolved")
    },
    badgeClass: "bg-status-resolved/10 text-status-resolved",
    textClass: "text-status-resolved",
    dotClass: "bg-status-resolved",
  },
  Reopened: {
    get label() {
      return t("enums.status.Reopened")
    },
    badgeClass: "bg-status-reopened/10 text-status-reopened",
    textClass: "text-status-reopened",
    dotClass: "bg-status-reopened",
  },
  Closed: {
    get label() {
      return t("enums.status.Closed")
    },
    badgeClass: "bg-status-closed/10 text-status-closed",
    textClass: "text-status-closed",
    dotClass: "bg-status-closed",
  },
}

export const PING_PONG_BADGE_CLASS = "bg-status-pingpong/10 text-status-pingpong"

export const PING_PONG_META = labelRecord<PingPongReason>(["UserReply", "VendorCheck", "ConditionChange", "Question"], (k) =>
  t(`enums.pingPong.${k}`),
)

export const TYPE_META = labelRecord<TicketType>(["Hardware", "Account", "Software", "Network"], (k) => t(`enums.type.${k}`))

export const PRIORITY_META: Record<TicketPriority, { label: string; dotClass: string; textClass: string }> = {
  Urgent: {
    get label() {
      return t("enums.priority.Urgent")
    },
    dotClass: "bg-priority-urgent",
    textClass: "text-priority-urgent",
  },
  Normal: {
    get label() {
      return t("enums.priority.Normal")
    },
    dotClass: "bg-priority-normal",
    textClass: "text-priority-normal",
  },
}

/**
 * 키마다 라벨을 "읽을 때" 번역해 돌려주는 Record. 언어를 바꾸면 다음 렌더에서 새 언어로 읽힌다
 * (모듈 최상단에서 t()를 미리 불러 담아 두면 처음 언어로 굳어 버리므로 getter로 둔다).
 */
export function labelRecord<K extends string>(keys: readonly K[], label: (key: K) => string): Readonly<Record<K, string>> {
  const record = {} as Record<K, string>
  for (const key of keys) Object.defineProperty(record, key, { get: () => label(key), enumerable: true })
  return record
}
