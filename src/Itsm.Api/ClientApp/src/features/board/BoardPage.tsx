import { useEffect, useMemo } from "react"
import { useNavigate, useParams } from "react-router-dom"
import { useAppDispatch, useAppSelector } from "@/app/hooks"
import { openTicketDrawer } from "@/app/uiSlice"
import { AppHeader } from "@/components/layout/AppHeader"
import { Button } from "@/components/ui/button"
import { useTicketsQuery } from "@/api/tickets"
import { BoardTable } from "./BoardTable"
import { BoardToolbar } from "./BoardToolbar"
import { BulkActionBar } from "./BulkActionBar"
import { SavedViewTabs } from "./SavedViewTabs"
import { selectBoardQuery, setPage, setSelected } from "./boardSlice"
import { buildMockTicketListResponse } from "./mockTickets"
import { TicketDetailDialog } from "@/features/ticket-detail/TicketDetailDialog"

// dev 전용 스위치: 백엔드(dotnet run) 없이 게시판 UI(필터/그룹/정렬/벌크액션)만 먼저 확인하고 싶을 때
// ClientApp/.env.local에 VITE_USE_MOCK_TICKETS=true를 넣으면 mock 데이터로 렌더링된다.
// 기본값은 항상 false이며, 이 페이즈의 완성본은 실제 GET /api/tickets를 호출한다.
const USE_MOCK = import.meta.env.VITE_USE_MOCK_TICKETS === "true"

export function BoardPage() {
  const dispatch = useAppDispatch()
  const navigate = useNavigate()
  const { id } = useParams<{ id: string }>()
  const board = useAppSelector((s) => s.board)

  // /tickets/:id로 바로 들어오거나 새로고침해도 해당 티켓 Sheet가 열리도록 URL -> Redux로 동기화.
  useEffect(() => {
    if (id) dispatch(openTicketDrawer(Number(id)))
  }, [id, dispatch])

  // 조회 조건이 실제로 바뀔 때만 참조가 바뀜 (행 선택 등 화면 전용 상태 변경에는 그대로) — boardSlice.ts 참고.
  const query = useAppSelector(selectBoardQuery)

  const ticketsQuery = useTicketsQuery(query)
  const mockData = useMemo(() => (USE_MOCK ? buildMockTicketListResponse(query) : null), [query])

  const data = USE_MOCK ? mockData : ticketsQuery.data
  const isLoading = USE_MOCK ? false : ticketsQuery.isLoading
  const isError = USE_MOCK ? false : ticketsQuery.isError
  const isFetching = USE_MOCK ? false : ticketsQuery.isFetching

  const totalPages = data ? Math.max(1, Math.ceil(data.totalCount / board.pageSize)) : 1

  return (
    <div className="mx-auto max-w-[1360px] px-7 pt-5 pb-20">
      <AppHeader />
      <SavedViewTabs />
      <BoardToolbar />
      <BulkActionBar />

      {isError && (
        <div className="rounded-[10px] border border-destructive/30 bg-destructive/10 px-4 py-10 text-center text-sm text-destructive">
          티켓 목록을 불러오지 못했어요.(백엔드 확인)
        </div>
      )}

      {isLoading && !isError && (
        <div className="rounded-[10px] border border-border bg-card px-4 py-14 text-center text-sm text-muted-foreground">
          불러오는 중...
        </div>
      )}

      {!isLoading && !isError && data && (
        <>
          <BoardTable
            groups={data.groups}
            selectedIds={board.selectedIds}
            onSelectedIdsChange={(ids) => dispatch(setSelected(ids))}
            onRowClick={(ticketId) => navigate(`/tickets/${ticketId}`)}
            isFetching={isFetching}
          />

          <div className="mt-3 flex items-center justify-between text-xs text-muted-foreground">
            <span>
              총 <span className="font-mono font-semibold text-foreground">{data.totalCount}</span>건
            </span>
            <div className="flex items-center gap-2">
              <Button
                variant="outline"
                size="sm"
                disabled={board.page <= 1}
                onClick={() => dispatch(setPage(board.page - 1))}
              >
                이전
              </Button>
              <span className="font-mono">
                {board.page} / {totalPages}
              </span>
              <Button
                variant="outline"
                size="sm"
                disabled={board.page >= totalPages}
                onClick={() => dispatch(setPage(board.page + 1))}
              >
                다음
              </Button>
            </div>
          </div>
        </>
      )}

      <TicketDetailDialog />
    </div>
  )
}
