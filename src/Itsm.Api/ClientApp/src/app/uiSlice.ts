import { createSlice, type PayloadAction } from "@reduxjs/toolkit"

// 게시판/상세드로어를 가로지르는 아주 작은 전역 UI 상태.
// "지금 어떤 티켓의 상세 드로어가 열려있는지"만 여기서 관리 — 나머지 화면별 상태는 각 feature 슬라이스로.
interface UiState {
  selectedTicketId: number | null
}

const initialState: UiState = {
  selectedTicketId: null,
}

const uiSlice = createSlice({
  name: "ui",
  initialState,
  reducers: {
    openTicketDrawer(state, action: PayloadAction<number>) {
      state.selectedTicketId = action.payload
    },
    closeTicketDrawer(state) {
      state.selectedTicketId = null
    },
  },
})

export const { openTicketDrawer, closeTicketDrawer } = uiSlice.actions
export default uiSlice.reducer
