import { configureStore } from "@reduxjs/toolkit"
import boardReducer from "@/features/board/boardSlice"

// 기능별 Redux 슬라이스를 조립하는 지점. 서버 데이터는 전부 TanStack Query(각 features/<기능>/api.ts)가
// 갖고 있고, Redux에는 화면 상태만 둔다 — 현재는 게시판 필터/정렬/선택 상태(boardSlice) 하나뿐.
// 상세 모달이 열린 티켓은 Redux가 아니라 URL(/tickets/:id)이 기준이다(TicketDetailDialog 참고).
export const store = configureStore({
  reducer: {
    board: boardReducer,
  },
})

export type RootState = ReturnType<typeof store.getState>
export type AppDispatch = typeof store.dispatch
