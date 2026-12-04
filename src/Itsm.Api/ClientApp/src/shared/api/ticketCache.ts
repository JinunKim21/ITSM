import type { QueryClient } from "@tanstack/react-query"
import { ticketKeys } from "./queryKeys"

/**
 * 티켓을 바꾸는 mutation(수정, 상태 변경, 담당자·참조자 추가/삭제)의 공통 onSuccess.
 * 1) 서버가 돌려준 최신 상세 DTO를 상세 캐시에 바로 넣고
 * 2) ["tickets"] 전체를 무효화해서 게시판 목록도 다시 받아온다.
 *
 * 나중에 SignalR을 붙이면 "다른 사람이 바꾼 티켓"도 이 함수(또는 invalidate 부분)로 갱신하면 된다.
 */
export function applyTicketChange<T>(queryClient: QueryClient, ticketId: number, detail: T) {
  queryClient.setQueryData(ticketKeys.detail(ticketId), detail)
  void queryClient.invalidateQueries({ queryKey: ticketKeys.all })
}
