import { i18n, t } from "@/shared/i18n"
import { labelRecord } from "@/shared/lib/enumMeta"
import type { GroupByOption, SortByOption } from "./types"

// 게시판 툴바의 Group by / Sort 옵션 라벨(읽는 순간의 언어로).

export const GROUP_BY_LABELS = labelRecord<GroupByOption>(["none", "status", "priority", "type", "assignee"], (k) =>
  t(`board.groupByOptions.${k}`),
)

export const SORT_BY_LABELS = labelRecord<SortByOption>(
  ["updatedAt", "createdAt", "priority", "status", "ticketNumber"],
  (k) => t(`board.sortOptions.${k}`),
)

/**
 * 게시판 그룹 머리글. 서버가 주는 key가 상태·우선순위·유형 값이거나 "unassigned"/"all"이면 화면 언어로 번역하고,
 * 그 외(담당자별 그룹 = 사람 이름)는 서버가 준 label을 그대로 쓴다.
 */
export function groupLabel(key: string, serverLabel: string): string {
  for (const prefix of ["enums.status", "enums.priority", "enums.type", "enums.group"]) {
    const id = `${prefix}.${key}`
    // key가 서버 값이라 키 이름을 미리 알 수 없다 — 있는지 확인한 뒤 번역(타입 검사는 우회).
    if (i18n.exists(id)) return i18n.t(id as never)
  }
  return serverLabel
}
