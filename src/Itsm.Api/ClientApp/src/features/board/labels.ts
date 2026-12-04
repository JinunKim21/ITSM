// 게시판 툴바의 Group by / Sort 옵션 라벨.

export const GROUP_BY_LABELS: Record<string, string> = {
  none: "그룹 없음",
  status: "상태",
  priority: "우선순위",
  type: "유형",
  assignee: "담당자",
}

export const SORT_BY_LABELS: Record<string, string> = {
  updatedAt: "최근 업데이트순",
  createdAt: "생성일순",
  priority: "우선순위순",
  status: "상태순",
  ticketNumber: "티켓번호순",
}
