import { rowSelectionFeature, tableFeatures } from "@tanstack/react-table"

// TanStack Table v9는 v8과 달리 각 테이블이 실제 쓰는 기능만 명시적으로 등록해야 한다
// (getCoreRowModel() 같은 옵션 대신 tableFeatures()에 feature 슬롯을 등록하는 방식으로 API가 바뀜).
// 게시판은 정렬/필터/그룹을 서버가 이미 끝내서 내려주므로(BoardTable.tsx 주석 참고),
// 여기서는 벌크 액션 바를 위한 rowSelectionFeature만 등록한다.
export const boardTableFeatures = tableFeatures({ rowSelectionFeature })
