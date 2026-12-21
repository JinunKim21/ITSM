import { createSelector, createSlice, type PayloadAction } from "@reduxjs/toolkit"
import type { TicketPriority, TicketStatus } from "@/shared/api/types"
import type { GroupByOption, SlaStateOption, SortByOption, SortDirOption, TicketListQuery } from "./types"

// Redux Toolkit 담당 범위(결정 기록): 서버 상태(티켓 데이터 자체)는 전부 TanStack Query가 갖고 있고,
// Redux는 "게시판 화면의 클라이언트 UI 상태"만 담당한다 — 필터/그룹/정렬/페이지/행 선택/빠른 뷰 탭.
// 이 상태가 그대로 GET /api/tickets의 쿼리 파라미터로 변환된다(features/board/BoardPage.tsx 참고).

export type QuickView = "all" | "mine" | "observing" | "pingpong" | "overdue"

export interface BoardFilters {
  status: TicketStatus[]
  priority: TicketPriority[]
  /** 시스템 id 목록. 이 필드 추가(2026-12-21) 전에 저장된 뷰 JSON에는 없다(→ 빈 목록). */
  systemIds: number[]
  /** 카테고리 id 목록. 위와 같음. */
  categoryIds: number[]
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
  /** Group by가 없을 때만 쓰는 페이지 번호. */
  page: number
  pageSize: number
  /** Group by가 있을 때 "더 보기"로 펼친 그룹의 건수(그룹 key → 건수). 없는 그룹은 GROUP_SIZE건. 조회 조건이 바뀌면 비운다. */
  groupLimits: Record<string, number>
  selectedIds: number[]
  activeQuickView: QuickView
  /** GET /api/saved-views에서 불러온 뷰를 골랐을 때만 채워짐 (없으면 quick view 사용 중). */
  activeSavedViewId: number | null
}

/** Group by가 있을 때 그룹마다 처음 보여주는 건수(서버 BoardGrouping.DefaultGroupSize와 같게). */
export const GROUP_SIZE = 10
/** "더 보기" 한 번에 늘어나는 건수. */
export const GROUP_SIZE_STEP = 20

const EMPTY_FILTERS: BoardFilters = {
  status: [],
  priority: [],
  systemIds: [],
  categoryIds: [],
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
  groupLimits: {},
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
      state.groupLimits = {}
      state.activeSavedViewId = null
    },
    setPriorityFilter(state, action: PayloadAction<TicketPriority[]>) {
      state.priority = action.payload
      state.page = 1
      state.groupLimits = {}
      state.activeSavedViewId = null
    },
    setSystemFilter(state, action: PayloadAction<number[]>) {
      state.systemIds = action.payload
      state.page = 1
      state.groupLimits = {}
      state.activeSavedViewId = null
    },
    setCategoryFilter(state, action: PayloadAction<number[]>) {
      state.categoryIds = action.payload
      state.page = 1
      state.groupLimits = {}
      state.activeSavedViewId = null
    },
    setSearch(state, action: PayloadAction<string>) {
      state.search = action.payload
      state.page = 1
      state.groupLimits = {}
    },
    setGroupBy(state, action: PayloadAction<GroupByOption>) {
      state.groupBy = action.payload
      state.page = 1
      state.groupLimits = {}
    },
    setSort(state, action: PayloadAction<{ sortBy: SortByOption; sortDir?: SortDirOption }>) {
      state.sortBy = action.payload.sortBy
      if (action.payload.sortDir) state.sortDir = action.payload.sortDir
    },
    setPage(state, action: PayloadAction<number>) {
      state.page = action.payload
    },
    /** 그룹 하나의 "더 보기" — 지금 보이는 건수에서 GROUP_SIZE_STEP건 더. */
    showMoreInGroup(state, action: PayloadAction<string>) {
      const key = action.payload
      state.groupLimits[key] = (state.groupLimits[key] ?? GROUP_SIZE) + GROUP_SIZE_STEP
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
      state.groupLimits = {}
      state.status = []
      state.priority = []
      state.systemIds = []
      state.categoryIds = []
      state.assigneeId = view === "mine" ? currentUserId : null
      state.observerId = view === "observing" ? currentUserId : null
      state.pingPongOnly = view === "pingpong"
      state.slaState = view === "overdue" ? "overdue" : null
    },
    /** 저장된 뷰(SavedView) 선택 — filtersJson을 파싱해서 그대로 적용. */
    applySavedView(state, action: PayloadAction<{ id: number; filters: BoardFilters }>) {
      state.activeSavedViewId = action.payload.id
      state.page = 1
      state.groupLimits = {}
      // 빈 필터에서 시작해 덮어쓴다 — 예전에 저장된 뷰 JSON에 없는 필드(observerId 등)가 이전 탭 값으로 남지 않게.
      // 유형(type) 필터는 시스템·카테고리로 바뀌어(2026-12-21) 예전 뷰의 type 값은 버린다.
      const { type: _legacyType, ...filters } = action.payload.filters as BoardFilters & { type?: unknown }
      void _legacyType
      Object.assign(state, EMPTY_FILTERS, filters)
    },
  },
})

export const {
  setStatusFilter,
  setPriorityFilter,
  setSystemFilter,
  setCategoryFilter,
  setSearch,
  setGroupBy,
  setSort,
  setPage,
  showMoreInGroup,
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
    (s: BoardRootState) => s.board.systemIds,
    (s: BoardRootState) => s.board.categoryIds,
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
    (s: BoardRootState) => s.board.groupLimits,
  ],
  (
    status,
    priority,
    systemIds,
    categoryIds,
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
    groupLimits,
  ): TicketListQuery => ({
    status,
    priority,
    systemIds,
    categoryIds,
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
    groupSize: GROUP_SIZE,
    groupLimits,
  }),
)

export default boardSlice.reducer
