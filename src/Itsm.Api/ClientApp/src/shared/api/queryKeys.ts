// 티켓 관련 TanStack Query 캐시 키. 여러 기능(board 목록, tickets 상세, 담당자/참조자/상태 변경)이
// 서로의 캐시를 갱신·무효화하므로 기능 폴더가 아니라 shared에 둔다.
// (저장된 뷰처럼 한 기능만 쓰는 키는 그 기능의 api.ts에 둔다.)

export const ticketKeys = {
  all: ["tickets"] as const,
  list: (query: unknown) => [...ticketKeys.all, "list", query] as const,
  detail: (id: number) => [...ticketKeys.all, "detail", id] as const,
  comments: (id: number) => [...ticketKeys.all, "comments", id] as const,
}
