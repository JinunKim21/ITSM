import { Route, Routes } from "react-router-dom"
import { BoardPage } from "@/features/board/BoardPage"
import { AdminPage } from "@/features/admin/AdminPage"
import { SignedOutPage } from "@/features/auth/SignedOutPage"
import { useSyncMyLanguage, useSyncMyTimeZone } from "@/features/me/api"

// 라우팅: 게시판이 기본 화면이고, 티켓 상세는 게시판 위에 뜨는 Sheet라서
// /tickets/:id도 같은 BoardPage를 렌더링한 뒤 id 파라미터로 해당 상세 모달을 연다 (딥링크 가능하게).
// /tickets/new도 /tickets/:id(id="new")로 매칭되며, 상세 모달이 "새 티켓" 작성 모드로 열린다.
// (별도 /tickets/new 라우트를 두면 :id 파라미터가 사라져 모달이 열리지 않으니 추가하지 말 것)
//
// /signed-out(로그아웃 안내)만 로그인 없이 보이는 화면이다. 거기서는 /api/me를 부르면 안 되므로
// 로그인 사용자 전용 동기화(시간대·언어)는 SignedInApp 안에서만 돈다.
function App() {
  return (
    <Routes>
      <Route path="/signed-out" element={<SignedOutPage />} />
      <Route path="*" element={<SignedInApp />} />
    </Routes>
  )
}

function SignedInApp() {
  // 어느 화면으로 들어오든: 브라우저 시간대를 서버에 저장(알림 메일 시각용), 화면 언어를 서버 저장값과 맞춤
  useSyncMyTimeZone()
  useSyncMyLanguage()

  return (
    <Routes>
      <Route path="/" element={<BoardPage />} />
      <Route path="/tickets/:id" element={<BoardPage />} />
      <Route path="/admin" element={<AdminPage />} />
    </Routes>
  )
}

export default App
