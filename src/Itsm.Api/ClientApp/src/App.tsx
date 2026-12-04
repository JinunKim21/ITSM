import { Route, Routes } from "react-router-dom"
import { BoardPage } from "@/features/board/BoardPage"

// 라우팅: 게시판이 기본 화면이고, 티켓 상세는 게시판 위에 뜨는 Sheet라서
// /tickets/:id도 같은 BoardPage를 렌더링한 뒤 id 파라미터로 해당 Sheet를 연다 (딥링크 가능하게).
function App() {
  return (
    <Routes>
      <Route path="/" element={<BoardPage />} />
      <Route path="/tickets/:id" element={<BoardPage />} />
    </Routes>
  )
}

export default App
