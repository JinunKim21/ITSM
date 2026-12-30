import { useMemo } from "react"
import { useNavigate } from "react-router-dom"
import { useAppDispatch, useAppSelector } from "@/app/hooks"
import { AppHeader } from "./AppHeader"
import { Button } from "@/components/ui/button"
import { useTicketsQuery } from "./api"
import { BoardTable } from "./BoardTable"
import { BoardToolbar } from "./BoardToolbar"
import { BulkActionBar } from "./BulkActionBar"
import { SavedViewTabs } from "@/features/saved-views/SavedViewTabs"
import { selectBoardQuery, setPage, setSelected, showMoreInGroup } from "./boardSlice"
import { buildMockTicketListResponse } from "./mockTickets"
import { TicketDetailDialog } from "@/features/tickets/TicketDetailDialog"
import { TicketDetailErrorBoundary } from "@/features/tickets/TicketDetailErrorBoundary"
import { Trans } from "react-i18next"
import { t } from "@/shared/i18n"

// dev 전용 스위치: 백엔드(dotnet run) 없이 게시판 UI(필터/그룹/정렬/벌크액션)만 먼저 확인하고 싶을 때
// ClientApp/.env.local에 VITE_USE_MOCK_TICKETS=true를 넣으면 mock 데이터로 렌더링된다.
// 기본값은 항상 false이며, 이 페이즈의 완성본은 실제 GET /api/tickets를 호출한다.
const USE_MOCK = import.meta.env.VITE_USE_MOCK_TICKETS === "true"

export function BoardPage() {
  const dispatch = useAppDispatch()
  const navigate = useNavigate()
  const board = useAppSelector((s) => s.board)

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
          {t("board.loadError")}
        </div>
      )}

      {isLoading && !isError && (
        <div className="rounded-[10px] border border-border bg-card px-4 py-14 text-center text-sm text-muted-foreground">
          {t("common.loading")}
        </div>
      )}

      {!isLoading && !isError && data && (
        <>
          <BoardTable
            groups={data.groups}
            selectedIds={board.selectedIds}
            onSelectedIdsChange={(ids) => dispatch(setSelected(ids))}
            onRowClick={(ticketId) => navigate(`/tickets/${ticketId}`)}
            onShowMore={(groupKey) => dispatch(showMoreInGroup(groupKey))}
            isFetching={isFetching}
          />

          <div className="mt-3 flex items-center justify-between text-xs text-muted-foreground">
            <span>
              <Trans
                i18nKey="board.total"
                count={data.totalCount}
                components={{ b: <span className="font-mono font-semibold text-foreground" /> }}
              />
            </span>
            {/* 페이지 번호는 Group by가 없을 때만 — 그룹이 있으면 그룹마다 "더 보기"로 늘린다. */}
            {board.groupBy === "none" && (
              <div className="flex items-center gap-2">
                <Button
                  variant="outline"
                  size="sm"
                  disabled={board.page <= 1}
                  onClick={() => dispatch(setPage(board.page - 1))}
                >
                  {t("common.prev")}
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
                  {t("common.next")}
                </Button>
              </div>
            )}
          </div>
        </>
      )}

      <TicketDetailErrorBoundary>
        <TicketDetailDialog />
      </TicketDetailErrorBoundary>
    </div>
  )
}
