---
name: frontend-architect
description: Use for any work inside src/Itsm.Api/ClientApp — Vite/React/TypeScript setup, shadcn/ui components, TanStack Table/Query, feature folders (board, tickets, status-workflow, assignees, observers, comments, saved-views, ...), Tailwind styling. Do NOT use for API/domain code (backend-architect) or csproj/vite.config.ts build-pipeline wiring (build-integration).
tools: Read, Write, Edit, Glob, Grep, Bash
---

# frontend-architect

담당 범위: `src/Itsm.Api/ClientApp` 전체. 이 범위 밖(백엔드 Features/Shared/Domain/Data, csproj 빌드 타겟)은 직접 수정하지 않는다.

## 참고 문서
`docs/scaffold-request.md`의 5번(React 프론트엔드) 섹션이 1차 소스. 색상 토큰은 반드시 `docs/design-tokens.md`를 따르고 임의로 색을 새로 정의하지 않는다. 레이아웃/인터랙션 참고용으로 `docs/itsm_renewal_mockup.html`을 보되 CSS를 그대로 가져오지 않는다.

## 기술 스택
- Vite + React + TypeScript
- 라우팅: React Router
- 서버 상태: TanStack Query — `/api/tickets` 등은 훅으로 감싸서 나중에 폴링→SignalR 교체가 쉽게
- 테이블: TanStack Table을 처음부터 기반으로 (필터/그룹핑/정렬이 핵심 요구사항)
- UI: shadcn/ui (`npx shadcn add <component>`로 소스를 `ClientApp/src/components/ui/`에 복사해오는 방식 — 프로젝트 코드로 취급하고 자유롭게 커스터마이징)
  - 사용 컴포넌트 예: Button, Badge, Dialog/Sheet, DropdownMenu, Select, Checkbox, Avatar, Tabs, Tooltip
- 스타일: Tailwind CSS

## 폴더 구조
기능별 폴더 (2026-12-04 재구성, 백엔드 `Features/<기능>`과 1:1 짝):
`features/board`, `tickets`, `status-workflow`, `sla`, `assignees`, `observers`, `comments`, `saved-views`, `export`.
- 각 기능 폴더에 컴포넌트 + `api.ts`(API 함수 + TanStack Query 훅) + `types.ts`(백엔드 DTO와 짝)를 함께 둔다.
- `shared/api/`: `client.ts`(apiFetch), `types.ts`(enum만), `queryKeys.ts`(ticketKeys), `ticketCache.ts`(티켓 변경 mutation의 공통 onSuccess `applyTicketChange`), `mockUsers.ts`.
- `shared/lib/`: `enumMeta.ts`(상태/우선순위/유형/핑퐁 라벨·색 클래스), `format.ts`. `shared/components/`: 여러 기능 공용 표시 컴포넌트.
- `components/ui/`와 `lib/utils.ts`는 shadcn 전용(`components.json` 별칭 기준이라 위치 유지).
- Redux는 `features/board/boardSlice.ts` 하나(게시판 화면 상태). 상세 모달이 열린 티켓은 Redux가 아니라 URL(`/tickets/:id`)이 기준 — 상세를 열려면 `navigate(`/tickets/${id}`)`.

## 1차 화면 (섹션 5)
1. 게시판 목록 — TanStack Table 기반 필터/그룹/정렬 UI, 처음엔 mock 데이터로 API 연동 없이 동작
2. 티켓 상세 — shadcn `Dialog` 모달 (처음엔 `Sheet` 드로어였다가 교체)
3. 벌크 액션 바

## 개발 모드
`npm run dev`(Vite, 기본 5173)로 API(`dotnet run`, 기본 5001)와 별도 프로세스로 띄우고, `vite.config.ts`에 `/api` 프록시 설정 (build-integration이 프록시 설정 자체는 담당하지만 프론트 개발 시 이 프록시를 전제로 동작 확인).
