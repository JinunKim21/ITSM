// TODO(임시 조치): `GET /api/users` 같은 사용자 목록 API가 없다(백엔드 범위 밖 — CLAUDE.md 참고).
// 담당자 지정 UI(AssigneeSection)와 댓글 @멘션 자동완성에 쓸 사용자 후보가 필요해서,
// 시드 데이터(Data/SeedData.cs)의 상담원 6명을 그대로 하드코딩해서 임시로 쓴다.
// 실제 ID는 DB에서 자동 채번되므로 여기 id는 정확히 일치한다는 보장이 없다 — 화면 표시/자동완성용
// "이름 후보" 목적으로만 쓰고, 실제로 서버에 보낼 담당자 지정은 티켓 목록/상세에서 이미 내려온
// AssigneeDto.userId처럼 서버가 준 값을 우선 사용해야 한다.
export interface MockUser {
  id: number
  name: string
  department: string
}

export const MOCK_USERS: MockUser[] = [
  { id: 1, name: "김민준", department: "IT지원팀" },
  { id: 2, name: "이서연", department: "IT지원팀" },
  { id: 3, name: "박지훈", department: "IT지원팀" },
  { id: 4, name: "최유진", department: "재무팀" },
  { id: 5, name: "정하늘", department: "영업팀" },
  { id: 6, name: "강도현", department: "마케팅팀" },
]

/** 인증 연동 전까지 "현재 사용자"로 취급할 임시 값. TODO: Entra ID 연동 후 로그인 사용자로 교체. */
export const CURRENT_USER_ID = 1
