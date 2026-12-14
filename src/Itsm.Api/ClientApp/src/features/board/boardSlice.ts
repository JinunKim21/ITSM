import { createSelector, createSlice, type PayloadAction } from "@reduxjs/toolkit"
import type { TicketPriority, TicketStatus, TicketType } from "@/shared/api/types"
import type { GroupByOption, SlaStateOption, SortByOption, SortDirOption, TicketListQuery } from "./types"

// Redux Toolkit 담당 범위(결정 기록): 서버 상태(티켓 데이터 자체)는 전부 TanStack Query가 갖고 있고,
// Redux는 "게시판 화면의 클라이언트 UI 상태"만 담당한다 — 필터/그룹/정렬/페이지/행 선택/빠른 뷰 탭.
// 이 상태가 그대로 GET /api/tickets의 쿼리 파라미터로 변환된다(features/board/BoardPage.tsx 참고).

export type QuickView = "all" | "mine" | "observing" | "pingpong" | "overdue"

export interface BoardFilters {
  status: TicketStatus[]
  priority: TicketPriority[]
  type: TicketType[]
  assigneeId: number | null
  /** "내 참조" — 이 사용자가 참조자(TicketObserver)인 티켓만. 저장된 뷰 JSON에는 없을 수 있다(이 필드 추가 전에 저장된 뷰). */
  observerId?: number | null
  pingPongOnly: boolean
  slaState: SlaStateOption
  search: string
}

export interface BoardState extends BoardFilters {
  groupBy: GroupByOption
  sortBy: SortByOption
  sortDir: SortDirOption
  page: number
  pageSize: number
  selectedIds: number[]
  activeQuickView: QuickView
  /** GET /api/saved-views에서 불러온 뷰를 골랐을 때만 채워짐 (없으면 quick view 사용 중). */
  activeSavedViewId: number | null
}

const EMPTY_FILTERS: BoardFilters = {
  status: [],
  priority: [],
  type: [],
  assigneeId: null,
  observerId: null,
  pingPongOnly: false,
  slaState: null,
  search: "",
}

const initialState: BoardState = {
  ...EMPTY_FILTERS,
  groupBy: "status",
  sortBy: "updatedAt",
  sortDir: "desc",
  page: 1,
  pageSize: 50,
  selectedIds: [],
  activeQuickView: "all",
  activeSavedViewId: null,
}

const boardSlice = createSlice({
  name: "board",
  initialState,
  reducers: {
    setStatusFilter(state, action: PayloadAction<TicketStatus[]>) {
      state.status = action.payload
      state.page = 1
      state.activeSavedViewId = null
    },
    setPriorityFilter(state, action: PayloadAction<TicketPriority[]>) {
      state.priority = action.payload
      state.page = 1
      state.activeSavedViewId = null
    },
    setTypeFilter(state, action: PayloadAction<TicketType[]>) {
      state.type = action.payload
      state.page = 1
      state.activeSavedViewId = null
    },
    setSearch(state, action: PayloadAction<string>) {
      state.search = action.payload
      state.page = 1
    },
    setGroupBy(state, action: PayloadAction<GroupByOption>) {
      state.groupBy = action.payload
    },
    setSort(state, action: PayloadAction<{ sortBy: SortByOption; sortDir?: SortDirOption }>) {
      state.sortBy = action.payload.sortBy
      if (action.payload.sortDir) state.sortDir = action.payload.sortDir
    },
    setPage(state, action: PayloadAction<number>) {
      state.page = action.payload
    },
    toggleSelected(state, action: PayloadAction<number>) {
      const idx = state.selectedIds.indexOf(action.payload)
      if (idx === -1) state.selectedIds.push(action.payload)
      else state.selectedIds.splice(idx, 1)
    },
    setSelected(state, action: PayloadAction<number[]>) {
      state.selectedIds = action.payload
    },
    clearSelection(state) {
      state.selectedIds = []
    },
    /** 상단 뷰 탭(전체/내 담당/내 참조/핑퐁 지연중/SLA 초과) 클릭 — 필터를 프리셋으로 한 번에 갈아끼운다. */
    applyQuickView(state, action: PayloadAction<{ view: QuickView; currentUserId: number | null }>) {
      const { view, currentUserId } = action.payload
      state.activeQuickView = view
      state.activeSavedViewId = null
      state.page = 1
      state.status = []
      state.priority = []
      state.type = []
      state.assigneeId = view === "mine" ? currentUserId : null
      state.observerId = view === "observing" ? currentUserId : null
      state.pingPongOnly = view === "pingpong"
      state.slaState = view === "overdue" ? "overdue" : null
    },
    /** 저장된 뷰(SavedView) 선택 — filtersJson을 파싱해서 그대로 적용. */
    applySavedView(state, action: PayloadAction<{ id: number; filters: BoardFilters }>) {
      state.activeSavedViewId = action.payload.id
      state.page = 1
      // 빈 필터에서 시작해 덮어쓴다 — 예전에 저장된 뷰 JSON에 없는 필드(observerId 등)가 이전 탭 값으로 남지 않게.
      Object.assign(state, EMPTY_FILTERS, action.payload.filters)
    },
  },
})

export const {
  setStatusFilter,
  setPriorityFilter,
  setTypeFilter,
  setSearch,
  setGroupBy,
  setSort,
  setPage,
  toggleSelected,
  setSelected,
  clearSelection,
  applyQuickView,
  applySavedView,
} = boardSlice.actions

// RootState를 store.ts에서 가져오면 store.ts ↔ boardSlice.ts 순환 참조가 생기므로,
// 이 셀렉터가 실제로 필요로 하는 모양({ board })만 받는다.
type BoardRootState = { board: BoardState }

/**
 * BoardState 중 "서버 조회 조건"만 뽑아 GET /api/tickets용 쿼리 객체로 만든다.
 * 조회 조건 필드가 하나라도 바뀔 때만 새 객체를 반환하고, selectedIds/activeQuickView/
 * activeSavedViewId 같은 화면 전용 상태만 바뀌면 이전 참조를 그대로 돌려준다
 * → useEffect/useMemo의 [query] 의존성이 행 선택 등에 반응하지 않는다.
 * 새 필터 필드를 추가할 때는 아래 input selector 목록과 결과 객체 양쪽에 넣을 것.
 */
export const selectBoardQuery = createSelector(
  [
    (s: BoardRootState) => s.board.status,
    (s: BoardRootState) => s.board.priority,
    (s: BoardRootState) => s.board.type,
    (s: BoardRootState) => s.board.assigneeId,
    (s: BoardRootState) => s.board.observerId ?? null,
    (s: BoardRootState) => s.board.pingPongOnly,
    (s: BoardRootState) => s.board.slaState,
    (s: BoardRootState) => s.board.search,
    (s: BoardRootState) => s.board.groupBy,
    (s: BoardRootState) => s.board.sortBy,
    (s: BoardRootState) => s.board.sortDir,
    (s: BoardRootState) => s.board.page,
    (s: BoardRootState) => s.board.pageSize,
  ],
  (
    status,
    priority,
    type,
    assigneeId,
    observerId,
    pingPongOnly,
    slaState,
    search,
    groupBy,
    sortBy,
    sortDir,
    page,
    pageSize,
  ): TicketListQuery => ({
    status,
    priority,
    type,
    assigneeId,
    observerId,
    pingPongOnly,
    slaState,
    search,
    groupBy,
    sortBy,
    sortDir,
    page,
    pageSize,
  }),
)

export default boardSlice.reducer
