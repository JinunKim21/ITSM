# ITSM Renewal — 프로젝트 구성 요약

> 작성일: 2026-12-04 · 기준: 현재 저장소 코드 + `CLAUDE.md` + `docs/progress-log.md`
> 상세 설계 근거는 `CLAUDE.md`(결정 기록), 페이즈별 진행/검증 내역은 `docs/progress-log.md` 참고.

## 1. 개요

사내 IT 헬프데스크(ITSM) 웹 애플리케이션 리뉴얼. 사용자는 IT팀 상담원 약 100명, 요청자는 전 직원.

**핵심 요구사항**: 게시판형 티켓 목록(필터/Group by/정렬), Excel·CSV·Power BI 내보내기, Teams 알림, 티켓당 다중 담당자, 공개 댓글/내부 메모 + @멘션, Resolved 후 자동종료(D-3)/재오픈, 핑퐁 상태(지연 사유) 시 SLA 타이머 자동 정지·재개.

**진행 현황**: 스캐폴딩 Phase 1~5 완료(2026-08-31). 이후 티켓 상세 딥링크 라우트(2026-09-21), 상세 화면 Sheet → Dialog 전환, 참조자(Observer) 기능(2026-12-03) 추가.

## 2. 기술 스택

| 영역 | 사용 기술 |
|---|---|
| 백엔드 | ASP.NET Core (.NET 10, `net10.0`), Controllers 기반 Web API |
| ORM / DB | EF Core 10 + SQL Server (로컬: `(localdb)\MSSQLLocalDB`) |
| API 문서 | Microsoft.AspNetCore.OpenApi + Swashbuckle SwaggerUI |
| 프론트엔드 | React 19, TypeScript 6, Vite 8 (CSR 전용 SPA) |
| UI | shadcn/ui(radix-ui), Tailwind CSS v4 (CSS-first, `index.css`의 `@theme inline`) |
| 상태 관리 | 서버 상태: TanStack Query v5 / UI 상태: Redux Toolkit |
| 테이블 | TanStack Table v9 (`tableFeatures()` 방식, 행 선택만 사용) |
| 라우팅 / 알림 | react-router-dom v7 / sonner(토스트) |
| 린트 | oxlint |
| 테스트 | xUnit (`tests/Itsm.Api.Tests` — 현재 빈 기본 테스트만 있음) |

## 3. 폴더 구조

```
itsm/
├── itsm.slnx                     솔루션 (Itsm.Api + Itsm.Api.Tests)
├── CLAUDE.md                     프로젝트 지침 + 결정 기록 (최신 기준 문서)
├── PROJECT_SUMMARY.md            ← 이 문서
├── docs/
│   ├── scaffold-request.md       요구사항/설계 스펙 원본
│   ├── design-tokens.md          색상 토큰
│   ├── itsm_renewal_mockup.html  화면 목업
│   ├── progress-log.md           페이즈별 진행/검증 로그
│   └── lessons.md                (현재 비어 있음)
├── .claude/agents/               서브에이전트 4종
├── src/Itsm.Api/
│   ├── Features/                 기능별 Controller + Service + DTO (상세 트리는 12.2)
│   │                             Board, Tickets, StatusWorkflow, Sla, Assignees, Observers, Comments, SavedViews, Export
│   ├── Shared/                   ServiceResult, ApiControllerBase, EnumLabels
│   ├── Domain/                   엔티티 + Enums
│   ├── Data/                     AppDbContext, SeedData, Migrations/
│   ├── Hubs/                     SignalR (폴더만, 미구현)
│   ├── ClientApp/                React 프론트엔드 (src/features/<기능>이 백엔드 Features와 1:1, 상세 트리는 12.3)
│   ├── wwwroot/                  소스 트리엔 비어 있음 (publish 출력에만 채워짐)
│   ├── Program.cs
│   └── appsettings*.json
└── tests/Itsm.Api.Tests/
```

## 4. 도메인 모델 (DB 스키마)

| 엔티티 | 주요 필드 / 설명 |
|---|---|
| `User` | Name, Email, Department, `EntraObjectId?`(인증 연동 대비) |
| `Ticket` | `TicketNumber`(HD-xxxx), Title, Description, Requester, Type, Priority, Status, `PingPongReason?`, Created/Updated/Resolved/ClosedAt, `DuplicateOfTicketId?` |
| `TicketAssignee` | 티켓–담당자 N:M, `IsPrimary`(티켓당 최대 1개 — 필터 유니크 인덱스), AssignedAt |
| `TicketObserver` | 참조자, 복합키(TicketId+UserId), AddedAt (역할 구분 없음) |
| `TicketComment` | Author, Body, `IsInternal`(공개/내부 메모 구분) |
| `CommentMention` | 댓글 @멘션 대상 (복합키 CommentId+MentionedUserId) |
| `TicketStatusEvent` | From/ToStatus, PingPongReason, `IsSlaPauseEvent`, ChangedBy, Reason |
| `TicketAttachment` | 첨부 메타데이터(BlobUrl만 저장, 실업로드 미구현) |
| `SlaPolicy` | Type×Priority별 FirstResponseHours, ResolutionHours, AutoCloseDaysAfterResolved |
| `SavedView` | Name, OwnerUserId, `FiltersJson`(파싱 없이 문자열 저장) |

**Enum**: `TicketType`(Hardware/Account/Software/Network), `TicketPriority`(Normal/Urgent), `TicketStatus`(Received/Triage/InProgress/Resolved/Reopened/Closed), `PingPongReason`(UserReply/VendorCheck/ConditionChange/Question). API에선 문자열로 직렬화(`JsonStringEnumConverter`).

**마이그레이션**: `InitialCreate`(2026-08-13) → `AddSavedView`(2026-08-14) → `AddTicketObserver`(2026-12-03) → `RemoveObserverRole`(2026-12-04, 참조자 역할 컬럼 삭제).

## 5. 핵심 비즈니스 로직

### 상태 전이
```
Received   → Triage, InProgress
Triage     → InProgress
InProgress → Resolved
Resolved   → Closed, Reopened
Reopened   → InProgress
Closed     → (전이 불가)
```
- 허용 외 전이는 400. `Reopened`는 `Reason` 필수, 이때 `ResolvedAt`/`ClosedAt` 초기화.
- `Resolved` 진입 시 `ResolvedAt` 기록.
- `InProgress`를 벗어날 때 핑퐁 사유가 남아 있으면 서버가 자동 해제 + 재개 이벤트 기록.
- 같은 상태로 PATCH하면 "핑퐁 사유만 변경" 요청으로 처리. `UpdatePingPongReason` 플래그로 "null로 지움"과 "건드리지 않음"을 구분.

### SLA 정지(핑퐁) — 이벤트 소싱
- 누적 정지 시간은 컬럼에 캐싱하지 않고 `IsSlaPauseEvent=true` 이벤트로부터 매번 계산(`Features/Sla/SlaCalculator`). 감사 추적과 재계산·소급 적용이 가능하도록.
- `IsOverdue` = `(기준시각 − CreatedAt) − 정지시간 > ResolutionHours`. Closed는 false, Resolved는 `ResolvedAt` 기준, 나머지는 현재 시각 기준.

### 자동 종료
- `AutoCloseBackgroundService`(IHostedService)가 Resolved 후 `AutoCloseDaysAfterResolved`일(시드 3일)이 지난 티켓을 Closed 처리.
- 행위자는 시스템 계정이 없어 "대표 담당자 → 첫 담당자 → 요청자" 순으로 대체.

### 담당자 / 참조자
- 대표 담당자 교체 시 기존 `IsPrimary`를 먼저 false로 내린 뒤 새 행을 true로(같은 트랜잭션).
- 대표 담당자를 삭제하면 `AssignedAt`이 가장 이른 담당자를 자동 승격.
- 담당자이면서 참조자일 수 없음: 담당자를 참조자로 추가하면 409, 참조자를 담당자로 지정하면 참조자 행 자동 제거.

### 목록 조회
- 필터 → 정렬 → 페이징 → 페이지 내 그룹핑 순서. `totalCount`는 페이징 전 기준.
- `status/priority/type/assigneeId/observerId/pingPongOnly/search`는 SQL, `slaState=overdue`·정렬·그룹핑은 인메모리.
- 티켓 번호는 현재 최댓값 + 1로 채번(동시성 락 없음).

## 6. API 라우트

```
GET    /api/tickets                          필터/그룹핑/정렬/페이징 (groups + totalCount)
GET    /api/tickets/{id}                     상세 + 댓글·상태이력 병합 타임라인
POST   /api/tickets                          생성 (Observers 동시 지정 가능)
PATCH  /api/tickets/{id}
PATCH  /api/tickets/{id}/status              상태 전이 + 핑퐁 사유 변경
POST   /api/tickets/{id}/assignees
DELETE /api/tickets/{id}/assignees/{userId}
POST   /api/tickets/{id}/observers           이미 참조자면 변경 없이 성공(멱등)
DELETE /api/tickets/{id}/observers/{userId}
GET    /api/tickets/{id}/comments
POST   /api/tickets/{id}/comments
GET    /api/tickets/export?format=xlsx|csv   스텁 (501)
GET    /api/tickets/export/powerbi           스텁 (501)
GET    /api/saved-views?ownerUserId=
POST   /api/saved-views
```
인증이 없어서 행위자(`ActorUserId`, `AuthorId`, `CreatedByUserId`, `OwnerUserId`)를 요청 바디로 받음. Entra ID를 연동하면 Claims에서 가져오도록 바꿔야 함(TODO 주석 있음).

## 7. 프론트엔드 (ClientApp)

| 경로 | 내용 |
|---|---|
각 기능 폴더에는 컴포넌트 + `api.ts`(API 함수 + TanStack Query 훅) + `types.ts`(백엔드 DTO와 짝)가 함께 있다.

| 경로 | 내용 |
|---|---|
| `App.tsx` | 라우트 `/`, `/tickets/:id` (둘 다 `BoardPage`, id가 있으면 상세 모달 오픈) |
| `features/board/` | BoardPage, AppHeader("새 티켓"·내보내기 버튼), BoardToolbar(필터/그룹/정렬), BoardTable + columns, BulkActionBar(벌크 상태변경·담당자 지정, 재오픈 사유 다이얼로그), boardSlice, mockTickets, labels |
| `features/tickets/` | CreateTicketDialog, TicketDetailDialog(상세 모달 — 아래 기능들의 Section을 조립) |
| `features/status-workflow/` | StatusSection, StatusBadge/PingPongTag, statusTransitions(서버 규칙 미러) |
| `features/sla/` | SlaTag |
| `features/assignees/` | AssigneeSection, AvatarStack |
| `features/observers/` | ObserverSection, ObserverPicker(생성·상세 공용) |
| `features/comments/` | CommentTimeline(댓글+상태이력), CommentComposer(공개/내부, @멘션) |
| `features/saved-views/` | SavedViewTabs |
| `features/export/` | api.ts만 (501 스텁 호출) |
| `shared/` | api/(client, enum 타입, queryKeys, ticketCache, mockUsers), lib/(enumMeta, format), components/(PriorityDot) |
| `app/` | Redux store 조립 (슬라이스는 `boardSlice` 하나) |
| `components/ui/`, `lib/utils.ts` | shadcn/ui 전용 (avatar, badge, button, checkbox, dialog, dropdown-menu, input, label, select, separator, sheet, sonner, tabs, textarea, tooltip) |

- 상세 모달은 URL이 기준: 행을 클릭하면 `/tickets/{id}`로 이동하고, 모달을 닫으면 `/`로 돌아감. 새로고침해도 모달이 유지됨. Redux에는 모달 상태를 두지 않음.
- 게시판은 30초 간격으로 폴링. `VITE_USE_MOCK_TICKETS=true`(`.env.local`)를 설정하면 mock 데이터로 바뀜.
- 벌크 액션은 전용 API 없이 단건 API를 `Promise.allSettled`로 반복 호출하고 결과를 토스트로 부분 안내.
- 사용자 조회 API가 없어서 `mockUsers.ts`에 6명을 하드코딩해 둠.

### 프론트 → 백엔드 통신 방식

프론트는 항상 **상대경로 `/api/...`** 로 `fetch`한다. 코드에 API 주소(base URL)가 없고, 실제 백엔드까지 가는 경로는 실행 모드에 따라 달라진다.

| 모드 | 경로 |
|---|---|
| 개발 | 브라우저 → Vite(`localhost:5173`) → `vite.config.ts`의 `/api` 프록시 → Kestrel(`localhost:5012`). 브라우저 입장에선 단일 origin이라 CORS 설정이 필요 없음 |
| 운영 | 브라우저 → Kestrel. 같은 서버가 `wwwroot`의 React 정적 파일과 API를 함께 서빙하므로 프록시·CORS 모두 불필요 |

**3단 구조**: `컴포넌트 → TanStack Query 훅 → 순수 API 함수 → apiFetch → fetch`

1. **`shared/api/client.ts` — `apiFetch` 공용 래퍼**
   - 바디가 있으면 `Content-Type: application/json`을 붙이고 `JSON.stringify`로 보냄.
   - 응답이 실패(`!res.ok`)하면 `ApiError(status, message, body)`를 던짐. 메시지는 서버 응답의 `message` 필드를 우선 사용.
   - 204 응답은 `undefined`로 반환.
   - `buildQueryString`은 null/undefined/빈 문자열 값을 제외하고 쿼리스트링을 만듦.
2. **`features/<기능>/api.ts` — 엔드포인트별 순수 함수** (예: `features/status-workflow/api.ts`의 `updateTicketStatus` → `PATCH /api/tickets/{id}/status`)
   - 목록 필터 배열은 `status=InProgress,Triage`처럼 콤마로 이어서 보냄(서버 `BoardController`가 직접 파싱).
   - 요청/응답 타입은 각 기능의 `types.ts`에 있고 백엔드 `Features/<기능>/*Dtos.cs`와 짝을 이룸. 공용 enum만 `shared/api/types.ts`. enum은 문자열로 주고받음.
3. **TanStack Query 훅 (같은 `api.ts` 안) — 컴포넌트는 이 훅만 사용**
   - `useTicketsQuery`: 30초 폴링(`refetchInterval`), 페이지를 넘길 때 이전 데이터 유지(`keepPreviousData`).
   - `useTicketQuery(id)`: id가 있을 때만 호출.
   - 변경 훅(상태 변경, 담당자·참조자 추가/삭제, 수정): 성공하면 공용 `applyTicketChange`(`shared/api/ticketCache.ts`)가 서버가 돌려준 상세 DTO를 캐시에 바로 넣고(`setQueryData`), `["tickets"]` 키 전체를 무효화해 목록도 다시 받아옴.
   - 댓글 작성: 상세 캐시만 무효화(댓글이 상세 타임라인에 병합돼 내려오므로).
   - 전역 기본값(`main.tsx`): `retry: 1`, `staleTime: 10초`.

**참고**
- 인증이 없어서 토큰 헤더 없이 행위자(`actorUserId`, `authorId` 등)를 요청 바디에 넣음. Entra ID를 연동하면 `apiFetch`에 토큰 헤더를 추가하고 서버는 Claims에서 행위자를 가져와야 함.
- 컴포넌트가 훅만 바라보도록 분리해 둬서, SignalR로 전환할 때 훅 내부(폴링 → 소켓 이벤트 시 `invalidateQueries`)만 바꾸면 됨.
- 백엔드는 `observerId` 필터를 지원하지만 `listTickets`는 아직 이 파라미터를 보내지 않음.

## 8. 실행 / 빌드

**개발 모드** (프로세스 2개, HMR 유지)
```bash
cd src/Itsm.Api && dotnet run --launch-profile Development   # http://localhost:5012
cd src/Itsm.Api/ClientApp && npm run dev                      # http://localhost:5173, /api → 5012 프록시
```
⚠️ "Development HTTPS" 프로파일로 띄우면 `UseHttpsRedirection` 때문에 프록시가 우회되므로 반드시 http `Development` 프로파일을 쓸 것(VS F5로 실행할 때도 동일).

**프로덕션** (`dotnet publish -c Release`)
- csproj의 `NpmInstallAndBuildSpaForPublish` 타겟이 publish 때만 `npm install && npm run build`를 실행하고 `dist/**`를 publish 출력의 `wwwroot/`에 넣음.
- Kestrel 단일 프로세스로 동작하며 서버에 Node.js가 필요 없음.
- `Program.cs`: `UseDefaultFiles` + `UseStaticFiles` → `MapControllers` → `MapFallback("/api/{**path}")`(API 404 보호) → `MapFallbackToFile("index.html")`(SPA 딥링크).

## 9. 서브에이전트 (`.claude/agents/`)

| 에이전트 | 담당 |
|---|---|
| `backend-architect` | Features, Shared, Domain, Data |
| `frontend-architect` | ClientApp 전체 |
| `build-integration` | csproj 빌드 타겟, vite 프록시, Program.cs 정적 서빙 |
| `db-schema-reviewer` | 스키마 리뷰 전용 (코드 수정 안 함) |

## 10. 미구현 / 범위 제외 (TODO)

- Entra ID 인증 (현재 인증 없이 동작)
- SignalR 실시간 업데이트 (`Hubs/` 폴더만 있음)
- Teams 알림, Power BI 연동 (참조자도 알림 대상에 포함할 것)
- Excel/CSV 내보내기 (현재 501 스텁)
- Azure Blob Storage 첨부 업로드
- 사용자 목록 조회 API (프론트는 mock 사용 중)
- 참조자 필터 UI (`observerId` 파라미터는 API에만 있음)
- 관리자 페이지 + SLA 정책 수정 화면/API (소급 적용 여부 결정 필요)
- 자동 종료 스케줄러 고도화(Hangfire/Quartz.NET), 시스템 계정 도입
- 티켓 번호 채번 동시성 보강
- 단위 테스트 작성 (현재 빈 `UnitTest1`만 있음)

## 11. 주의사항

- `appsettings.json`(base)에 LocalDB 연결 문자열이 들어가 있음 → **배포 전에 운영 DB 연결 문자열로 반드시 교체**.
- `docs/progress-log.md`의 2026-09-21 항목은 `TicketDetailSheet.tsx`를 기준으로 쓰여 있지만, 지금은 `TicketDetailDialog.tsx`(모달)로 바뀌었음.
- `ClientApp/.omc/`, `tests/.omc/` 등 도구 세션 상태 파일 13개가 git에 커밋되어 있음. 저장소에서 빼고(`git rm --cached`) `.gitignore`에 `.omc/`를 추가하는 것을 권장.

## 12. 기능별 폴더 구조 (2026-12-04 적용 완료)

> 2026-12-04에 이 구조로 재구성했다. 목표는 프론트와 백엔드 폴더 이름을 같은 프로세스 이름으로 맞춰서, 프로세스 하나를 보려면 양쪽 폴더 하나씩만 열면 되게 하는 것.
> 바뀐 건 파일 위치·namespace·import 경로뿐이고, 동작·API URL·DB 스키마는 그대로다.
> 아래 트리의 `←` 표시는 재구성 전 위치다. **초안과 다르게 적용한 부분**은 12.6에 정리했다.

### 12.1 프로세스 → 폴더 대응표

| 프로세스 | 백엔드 | 프론트 |
|---|---|---|
| 게시판 목록 (필터/정렬/그룹/페이징) | `Features/Board` | `features/board` |
| 티켓 생성·수정·상세 | `Features/Tickets` | `features/tickets` |
| 상태 전이 + 핑퐁 | `Features/StatusWorkflow` | `features/status-workflow` |
| SLA 계산 + 자동 종료 | `Features/Sla` | `features/sla` |
| 담당자 | `Features/Assignees` | `features/assignees` |
| 참조자 | `Features/Observers` | `features/observers` |
| 댓글 + @멘션 | `Features/Comments` | `features/comments` |
| 저장된 뷰 | `Features/SavedViews` | `features/saved-views` |
| 내보내기 | `Features/Export` | `features/export` |

### 12.2 백엔드 (`src/Itsm.Api/`)

`←` 표시는 재구성 전 위치(또는 재구성 전 `TicketService`의 어느 메서드에서 왔는지)를 뜻한다.

```
src/Itsm.Api/
├── Program.cs
├── Features/
│   ├── Board/                         게시판 목록 조회
│   │   ├── BoardController.cs         GET /api/tickets
│   │   ├── BoardService.cs            ← TicketService: GetTicketListAsync, SortItems, GroupItems, MapToListItem
│   │   ├── TicketListQuery.cs         ← Contracts/TicketListQuery.cs
│   │   └── BoardDtos.cs               ← TicketListResponse, TicketGroupDto, TicketListItemDto
│   ├── Tickets/                       티켓 생성·수정·상세
│   │   ├── TicketsController.cs       GET /{id}, POST, PATCH /{id}
│   │   ├── TicketService.cs           ← CreateTicketAsync, UpdateTicketAsync, GetTicketDetailAsync, GenerateTicketNumberAsync
│   │   ├── TicketDetailMapper.cs      ← MapToDetail (여러 기능이 상세 DTO를 돌려주므로 공용)
│   │   ├── TicketDtos.cs              ← TicketDetailDto, CreateTicketRequest, UpdateTicketRequest
│   │   └── TicketTimelineEntryDto.cs
│   ├── StatusWorkflow/                상태 전이 + 핑퐁
│   │   ├── StatusController.cs        PATCH /{id}/status
│   │   ├── StatusWorkflowService.cs   ← UpdateStatusAsync
│   │   ├── StatusTransitions.cs       ← AllowedTransitions
│   │   └── StatusDtos.cs              ← UpdateTicketStatusRequest
│   ├── Sla/                           SLA 계산 + 자동 종료
│   │   ├── SlaCalculator.cs           ← CalculatePausedDuration, GetPausedDurations, PairPauseEvents,
│   │   │                                 ComputeIsOverdue, GetSlaPolicyLookupAsync
│   │   └── AutoCloseBackgroundService.cs
│   ├── Assignees/
│   │   ├── AssigneesController.cs     POST /{id}/assignees, DELETE /{id}/assignees/{userId}
│   │   ├── AssigneeService.cs         ← Add/RemoveAssigneeAsync
│   │   └── AssigneeDtos.cs
│   ├── Observers/
│   │   ├── ObserversController.cs     POST/DELETE /{id}/observers
│   │   ├── ObserverService.cs         ← Add/RemoveObserverAsync
│   │   └── ObserverDtos.cs
│   ├── Comments/
│   │   ├── CommentsController.cs      GET/POST /{id}/comments
│   │   ├── CommentService.cs          ← GetCommentsAsync, AddCommentAsync, MapComment
│   │   └── CommentDtos.cs
│   ├── SavedViews/
│   │   ├── SavedViewsController.cs
│   │   ├── SavedViewService.cs (+ ISavedViewService.cs)
│   │   └── SavedViewDtos.cs
│   └── Export/
│       └── ExportController.cs        export, export/powerbi (501 스텁)
├── Shared/
│   ├── ServiceResult.cs               ServiceResult, ServiceErrorType
│   ├── ApiControllerBase.cs           모든 기능 컨트롤러의 베이스 (ToErrorResult, OkOrError)
│   └── EnumLabels.cs                  ← StatusLabels, PriorityLabels, TypeLabels
├── Domain/      (그대로) 엔티티 + Enums
├── Data/        (그대로) AppDbContext, SeedData, Migrations
└── Hubs/        (그대로)
```

- `[Route("api/tickets")]`는 여러 컨트롤러에 같이 붙일 수 있어서 API URL은 변하지 않는다.
- 862줄짜리 `TicketService`와 `ITicketService`가 기능별 7개로 나뉘었다. 인터페이스는 각 서비스 파일 위쪽에 같이 있다.
- 변경 후 상세 DTO를 돌려줘야 하는 서비스(StatusWorkflow, Assignees, Observers)는 `ITicketService.GetTicketDetailAsync`를 주입받아 쓴다. SLA 계산이 필요한 서비스(Board, Tickets)는 `ISlaCalculator`를 주입받는다.
- 엔티티 → DTO 변환은 각 DTO 클래스의 `From()` 정적 메서드(`AssigneeDto.From`, `ObserverDto.From`, `CommentDto.From`)로 옮겼다.
- `Domain/`과 `Data/`는 쪼개지 않는다. `Ticket` 엔티티는 모든 기능이 같이 쓰고, EF 마이그레이션은 DbContext 하나에 묶여 있기 때문.

### 12.3 프론트 (`ClientApp/src/`)

```
src/
├── main.tsx, App.tsx
├── app/                               store.ts(슬라이스 조립), hooks.ts
├── features/
│   ├── board/
│   │   ├── BoardPage, BoardToolbar, BoardTable, columns, tableFeatures, BulkActionBar
│   │   ├── AppHeader.tsx              ← components/layout/ ("새 티켓"·내보내기 버튼)
│   │   ├── boardSlice.ts, mockTickets.ts
│   │   ├── labels.ts                  ← statusMeta 중 GROUP_BY_LABELS, SORT_BY_LABELS
│   │   ├── api.ts                     ← listTickets, useTicketsQuery
│   │   └── types.ts                   ← TicketListQuery, TicketListResponse, TicketListItemDto, GroupBy/Sort 옵션
│   ├── tickets/
│   │   ├── CreateTicketDialog.tsx     ← features/board/
│   │   ├── TicketDetailDialog.tsx     ← features/ticket-detail/ (각 기능의 Section을 조립, URL의 :id로 열림)
│   │   ├── api.ts                     ← getTicket, createTicket, updateTicket + 훅
│   │   └── types.ts                   ← TicketDetailDto, TicketTimelineEntryDto, Create/UpdateTicketRequest
│   ├── status-workflow/
│   │   ├── StatusSection.tsx, StatusBadge.tsx
│   │   ├── statusTransitions.ts       ← statusMeta 중 ALLOWED_TRANSITIONS (백엔드 StatusTransitions.cs 미러)
│   │   ├── api.ts                     ← updateTicketStatus + 훅
│   │   └── types.ts                   ← UpdateTicketStatusRequest
│   ├── sla/
│   │   └── SlaTag.tsx
│   ├── assignees/
│   │   ├── AssigneeSection.tsx, AvatarStack.tsx
│   │   ├── api.ts                     ← add/removeAssignee + 훅
│   │   └── types.ts                   ← AssigneeDto, AddAssigneeRequest
│   ├── observers/
│   │   ├── ObserverSection.tsx, ObserverPicker.tsx
│   │   ├── api.ts                     ← add/removeObserver + 훅
│   │   └── types.ts                   ← ObserverDto, AddObserverRequest
│   ├── comments/
│   │   ├── CommentTimeline.tsx, CommentComposer.tsx
│   │   ├── api.ts                     ← listComments, createComment + 훅
│   │   └── types.ts                   ← CommentDto, CreateCommentRequest
│   ├── saved-views/
│   │   ├── SavedViewTabs.tsx          ← features/board/
│   │   ├── api.ts                     ← api/savedViews.ts
│   │   └── types.ts                   ← SavedViewDto, CreateSavedViewRequest
│   └── export/
│       └── api.ts                     ← exportTickets, exportTicketsPowerBi (스텁)
├── shared/
│   ├── api/
│   │   ├── client.ts                  ← apiFetch, ApiError
│   │   ├── types.ts                   ← 공용 enum만 (TicketStatus, TicketPriority, TicketType, PingPongReason)
│   │   ├── queryKeys.ts               ← ticketKeys
│   │   ├── ticketCache.ts             ← 변경 훅들의 공통 onSuccess (applyTicketChange)
│   │   └── mockUsers.ts
│   ├── components/                    PriorityDot
│   └── lib/                           enumMeta(← statusMeta 중 공용 라벨·색 클래스), format
├── components/ui/                     (그대로) shadcn — 옮기면 components.json 별칭까지 바꿔야 해서 유지
└── lib/utils.ts                       (그대로) shadcn 전용 — 같은 이유로 유지
```

- `ticket-detail/`, `api/`, `components/domain/`, `components/layout/` 폴더는 없어졌다.
- `api/types.ts`(198줄)는 기능별 `types.ts`로 흩어졌다.

### 12.4 TanStack Query / Redux 배치

**TanStack Query: 기능별로 나뉜다.** 각 기능의 `api.ts`에 "API 함수 + 훅"이 같이 들어간다. 단, 캐시 키와 "티켓이 바뀌었을 때" 처리는 `shared/api`에 공용으로 둔다. 담당자·참조자·상태 변경 훅이 모두 성공 시 상세 캐시를 갱신하고(`setQueryData`) 목록을 무효화하는데, 이는 다른 기능(board, tickets)의 캐시를 건드리는 일이기 때문이다.

```ts
// shared/api/ticketCache.ts — 지금 6개 훅에 복사돼 있는 onSuccess를 하나로
export function applyTicketChange(queryClient, id, detail) {
  queryClient.setQueryData(ticketKeys.detail(id), detail)
  void queryClient.invalidateQueries({ queryKey: ticketKeys.all })
}
```
이렇게 하면 기능 폴더끼리 서로 import하지 않고 `shared`만 참조한다. 나중에 SignalR을 붙일 때도 이 파일 하나만 고치면 된다.

**Redux: 나눌 게 거의 없다.** 서버 데이터는 전부 TanStack Query가 맡고, Redux에는 화면 상태만 있다.

| 슬라이스 | 내용 | 재구성 후 |
|---|---|---|
| `boardSlice` | 필터, 검색, 그룹, 정렬, 페이지, 선택된 행, 퀵뷰, 활성 저장뷰 | `features/board/boardSlice.ts` (현재 위치 그대로) |
| `uiSlice` | `selectedTicketId`(상세 모달이 열린 티켓) | **제거함.** `TicketDetailDialog`가 URL(`/tickets/:id`)을 `useParams`로 직접 읽는다. 상세를 열려면 `navigate(`/tickets/${id}`)` |

- `app/store.ts`는 각 기능의 슬라이스를 조립하는 지점으로 남는다.
- 예외: `saved-views/SavedViewTabs`는 `boardSlice`의 필터를 읽고 바꾼다. 저장된 뷰가 "게시판 필터 조합의 스냅샷"이라서 생기는 의도된 의존이다.

| | 재구성 전 | 재구성 후 |
|---|---|---|
| TanStack Query | `api/tickets.ts` 1개에 전부 | 기능별 `api.ts` 7개 + export + `shared/api`(키, 캐시 갱신 처리) |
| Redux | `app/uiSlice` + `features/board/boardSlice` | `features/board/boardSlice` 하나 |

### 12.5 적용하면서 함께 바꾼 것 / 검증

- 백엔드 namespace(`Itsm.Api.Services`/`Controllers`/`Contracts` → `Itsm.Api.Features.*`, `Itsm.Api.Shared`)와 `Program.cs`의 DI 등록
- 프론트 import 경로 전체
- `CLAUDE.md` 폴더 구조·결정 기록, `.claude/agents/backend-architect.md`·`frontend-architect.md`의 담당 범위와 폴더 설명
- 검증: 백엔드 Release 빌드(경고 0), EF 모델-마이그레이션 일치 확인, 별도 임시 DB로 API를 띄워 전 엔드포인트 호출(성공·400·404·409·501, `/api` 404 가드) 확인. 프론트 `tsc -b`, oxlint(shadcn 기존 경고 외 0), `npm run build` 통과. 브라우저에서 실제 화면 클릭 확인은 하지 않았다.

### 12.6 초안과 다르게 적용한 것

- `lib/utils.ts`는 `shared/lib`로 옮기지 않았다. shadcn 컴포넌트와 `components.json`이 `@/lib/utils`를 기준으로 하므로 `components/ui`를 그대로 둔 것과 같은 이유.
- `AppHeader`는 `shared/components`가 아니라 `features/board`에 뒀다. 새 티켓 다이얼로그(tickets)와 내보내기(export)를 import하므로 shared에 두면 shared가 기능에 의존하게 되고, 게시판에서만 쓰인다.
- `statusMeta.ts`는 통째로 status-workflow로 옮기지 않고 셋으로 나눴다. 공용 라벨·색 클래스는 `shared/lib/enumMeta.ts`(게시판·상세·댓글이 다 씀), 전이 규칙은 `features/status-workflow/statusTransitions.ts`, Group/Sort 라벨은 `features/board/labels.ts`.
- 공용 enum 타입(`TicketStatus` 등)은 `shared/api/types.ts`에 남겼다.
- 백엔드에 `Shared/ApiControllerBase.cs`를 추가했다. 기존 `TicketsController`에 있던 에러 응답 변환(`ToErrorResult`)을 나뉜 컨트롤러들이 같이 쓰기 위함.
- 부수 효과: 새 티켓을 만든 뒤 상세를 자동으로 열 때 전에는 URL이 `/`에 머물렀는데, 이제 `/tickets/{새id}`로 이동한다(uiSlice 제거 결과).

## 13. 요청 → 조회 → 응답 흐름 (기능별 폴더 기준)

> 프론트 경로는 `ClientApp/src/` 기준, 백엔드 경로는 `src/Itsm.Api/` 기준이다. 통신 방식(프록시, apiFetch) 자체는 7장 "프론트 → 백엔드 통신 방식" 참고.

### 13.1 게시판 목록 조회 (`GET /api/tickets`)

```
[프론트] BoardPage ─ Redux(필터) ─▶ useTicketsQuery ─▶ listTickets ─▶ apiFetch ──┐
                                                                                  │ HTTP
[백엔드]  BoardController ─▶ BoardService ─▶ EF Core(DB) + SlaCalculator ◀────────┘
              │
              └─▶ JSON 응답 ─▶ apiFetch ─▶ TanStack Query 캐시 ─▶ BoardTable 렌더링
```

**① 프론트: 요청 만들기**

| 단계 | 파일 | 하는 일 |
|---|---|---|
| 조건 읽기 | `features/board/BoardPage.tsx` | Redux `boardSlice`에서 필터·정렬·그룹·페이지를 `selectBoardQuery`로 꺼냄 |
| 훅 호출 | `features/board/api.ts` → `useTicketsQuery(query)` | TanStack Query가 캐시 키 `["tickets","list",query]`(`shared/api/queryKeys.ts`)로 캐시를 먼저 확인. 없거나 오래됐으면 서버에 요청. 30초마다 자동 재조회 |
| URL 만들기 | 같은 파일 `listTickets` | `?status=InProgress,Triage&groupBy=status&page=1...` 형태로 쿼리스트링 생성 |
| 전송 | `shared/api/client.ts` → `apiFetch` | 상대경로 `/api/tickets?...`로 `fetch`. 개발 모드는 Vite(5173) 프록시가 Kestrel(5012)로 넘기고, 운영은 같은 서버라 바로 도착 |

**② 백엔드: 요청 받기 → 조회**

| 단계 | 파일 | 하는 일 |
|---|---|---|
| 라우팅 | `Features/Board/BoardController.cs` | `[Route("api/tickets")]` + `[HttpGet]`가 받음. 쿼리스트링을 파라미터로 바인딩하고, 콤마 리스트는 enum으로 직접 파싱(잘못된 값이면 400). 결과를 `TicketListQuery`에 담음 |
| 서비스 주입 | `Program.cs`의 DI | 컨트롤러 생성자에 `IBoardService`(→ `BoardService`)가 주입됨 |
| DB 조회 | `Features/Board/BoardService.cs` | `AppDbContext`(`Data/`)로 `Tickets`를 조회. 요청자·담당자는 `Include`로 함께 가져오고, 상태·우선순위·유형·담당자·검색 필터는 **SQL로** 처리 |
| SLA 계산 | `Features/Sla/SlaCalculator.cs` | 조회된 티켓들의 핑퐁 정지 이벤트를 한 번에 읽어 정지시간을 계산하고, SLA 정책표를 가져옴 |
| 가공 | `BoardService` | ① 엔티티를 목록 DTO로 변환(`AssigneeDto.From`, `SlaCalculator.ComputeIsOverdue`) ② overdue 필터 ③ 정렬 ④ 페이징 ⑤ 페이지 안에서 그룹핑(그룹 이름은 `Shared/EnumLabels.cs`). ②~⑤는 **인메모리** |
| 응답 | `BoardController` → `Ok(result)` | `TicketListResponse`(`Features/Board/BoardDtos.cs`)를 JSON으로 직렬화. 필드는 camelCase, enum은 `"InProgress"` 같은 문자열 |

**③ 프론트: 받아서 그리기**

| 단계 | 파일 | 하는 일 |
|---|---|---|
| 파싱 | `apiFetch` | JSON을 파싱해 `TicketListResponse` 타입(`features/board/types.ts`)으로 취급. 실패 응답이면 `ApiError`를 던짐 |
| 캐시 저장 | TanStack Query | 결과를 캐시에 넣고 `data / isLoading / isError`를 BoardPage에 돌려줌 |
| 렌더링 | `features/board/BoardTable.tsx` + `columns.tsx` | 그룹별로 행을 그림. 각 칸은 여러 기능의 표시 컴포넌트를 씀: `StatusBadge`(status-workflow), `SlaTag`(sla), `AvatarStack`(assignees), `PriorityDot`(shared). 한글 라벨과 색은 `shared/lib/enumMeta.ts` |

### 13.2 상세 열기 → 상태 변경 (`GET` 후 `PATCH`)

**상세 조회**
1. 행 클릭 → `navigate("/tickets/5")`
2. `features/tickets/TicketDetailDialog.tsx`가 URL의 `:id`를 읽고 `useTicketQuery(5)` 호출 → `GET /api/tickets/5`
3. 백엔드 `Features/Tickets/TicketsController` → `TicketService.GetTicketDetailAsync`
   - 댓글·상태이력·담당자·참조자를 `Include`로 조회
   - `SlaCalculator`로 정지시간 계산
   - `TicketDetailMapper`가 댓글과 상태이력을 시간순 타임라인으로 합쳐 `TicketDetailDto`를 만듦
4. 모달이 각 기능의 섹션을 조립해서 그림: `StatusSection`(status-workflow), `AssigneeSection`(assignees), `ObserverSection`(observers), `CommentTimeline`·`CommentComposer`(comments)

**상태 변경**

| 단계 | 파일 | 하는 일 |
|---|---|---|
| 버튼 클릭 | `features/status-workflow/StatusSection.tsx` | 누를 수 있는 상태는 `statusTransitions.ts`(서버 규칙 미러)로 미리 거름 |
| 요청 | `features/status-workflow/api.ts` → `useUpdateTicketStatusMutation` | `PATCH /api/tickets/5/status` + `{status, actorUserId, ...}` |
| 수신 | `Features/StatusWorkflow/StatusController.cs` | `IStatusWorkflowService`에 넘김 |
| 검증·저장 | `Features/StatusWorkflow/StatusWorkflowService.cs` | `StatusTransitions.IsAllowed`로 전이를 검사하고, `TicketStatusEvent` 기록과 `ResolvedAt` 세팅 후 `SaveChanges` |
| 응답 만들기 | 같은 서비스 | `ITicketService.GetTicketDetailAsync`로 **변경된 최신 상세**를 만들어 반환 |
| 실패 처리 | `Shared/ServiceResult` → `Shared/ApiControllerBase.OkOrError` | 실패하면 `400/404/409 + {message}` → 프론트 `apiFetch`가 `ApiError`로 던짐 → 토스트로 메시지 표시 |
| 화면 갱신 | `shared/api/ticketCache.ts` → `applyTicketChange` | ① 받은 상세를 상세 캐시에 바로 넣음 → 모달이 즉시 바뀜 ② `["tickets"]` 전체를 무효화 → 게시판 목록도 자동으로 다시 조회 |

담당자·참조자 추가/삭제도 폴더만 다를 뿐 흐름이 똑같다(`features/assignees` ↔ `Features/Assignees`, `features/observers` ↔ `Features/Observers`). 댓글 작성은 응답이 상세가 아니라 `CommentDto`라서, `applyTicketChange` 대신 상세 캐시만 무효화해 타임라인을 다시 받아온다.

### 13.3 어디를 보면 되나

| 궁금한 것 | 프론트 | 백엔드 |
|---|---|---|
| 이 화면이 어떤 API를 부르지? | `features/<기능>/api.ts` | `Features/<기능>/*Controller.cs` |
| 주고받는 데이터 모양은? | `features/<기능>/types.ts` | `Features/<기능>/*Dtos.cs` |
| 실제 비즈니스 로직은? | (없음, 화면만) | `Features/<기능>/*Service.cs` |
| 공통 처리 | `shared/api/`(fetch, 캐시 키, 캐시 갱신) | `Shared/`(ServiceResult, 에러 응답), `Data/`, `Domain/` |

같은 기능이면 양쪽 폴더 이름이 짝이라, 한 기능을 볼 때 두 폴더만 열면 된다.
