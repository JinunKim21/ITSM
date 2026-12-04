# ITSM Renewal 보일러플레이트 생성 요청

## 0. 진행 방식 — 페이즈 단위로 진행 (한 번에 전부 시키지 않는다)

이 문서는 전체 계획서다. **한 세션에서 전부 끝내려 하지 말고, 아래 페이즈 중 지시받은 페이즈까지만 진행하고 멈춰라.** 각 페이즈가 끝나면:
1. 무엇을 만들었는지 요약
2. 다음 페이즈로 넘어가기 전에 확인이 필요한 것(설계 판단, 애매했던 부분)이 있으면 질문
3. 실행 가능한 검증 명령(`dotnet build`, `dotnet ef migrations list` 등)이 있다면 실행해서 결과를 보여줄 것
4. `docs/progress-log.md` 파일이 없으면 새로 만들고, 있으면 이어서 이번 페이즈에 진행한 내용을 요약해서 추가로 기록할 것 (날짜, 이번 페이즈에서 한 일, 임의로 정한 결정, 다음 페이즈에서 이어갈 것 위주로 — 코드 diff를 그대로 붙여넣지 말고 사람이 읽을 요약으로)
ㅁ
**Phase 1 — 뼈대 준비** (섹션 6, 7, 2)
- `.claude/agents/`에 서브에이전트 정의 파일 생성
- 솔루션/프로젝트 폴더 구조만 생성 (빈 프로젝트, `dotnet new webapi`, `npm create vite` 수준)
- `CLAUDE.md` 초안 생성 (이후 페이즈 진행하며 계속 갱신)
- 이 단계에서는 아직 DB/API/React 컴포넌트 로직을 만들지 않는다

**Phase 2 — DB 스키마** (섹션 3)
- 엔티티, DbContext, 초기 마이그레이션, 시드 데이터
- 마이그레이션이 실제로 적용되는지(`dotnet ef database update`) 확인까지 하고 멈춘다

**Phase 3 — API** (섹션 4)
- 컨트롤러, 서비스 레이어, 상태 전이 규칙, 자동종료 배치
- Postman/curl 수준으로라도 엔드포인트 응답 확인

**Phase 4 — 프론트엔드** (섹션 5)
- React 프로젝트 구성, 목업 기반 컴포넌트 구현 (처음엔 mock 데이터로 API 연동 없이)
- 이후 실제 API와 연결

**Phase 5 — 빌드 연동 및 최종 검증** (섹션 2의 빌드 타겟)
- `.csproj` 빌드 타겟, `Program.cs` 정적 파일 서빙 설정
- `dotnet publish` 한 번으로 API+프론트 산출물이 함께 나오는지 검증

**사용 방법:** 매 세션 시작 시 "이 파일 읽고 Phase N까지만 진행해줘" 형태로 지시한다. 이전 페이즈가 이미 끝나 있다면 Claude Code가 기존 코드를 파악한 뒤 이어서 진행하면 된다.



---

## 1. 프로젝트 개요

**무엇을 만드나:** 사내 IT 헬프데스크(ITSM) 웹 애플리케이션 리뉴얼. 실사용자(IT팀 상담원)는 약 100명, 요청자는 전사 직원.

**핵심 요구사항:**
- 게시판형 티켓 목록 (필터 / Group by / Sort)
- Excel, CSV, Power BI로 내보내기
- Teams 알림 연동
- 티켓당 다중 담당자 지정
- 공개 댓글 / 내부 메모 구분 + @멘션
- Resolved 이후 자동종료(D-3) / 재오픈 로직
- **핑퐁 상태 처리**: 처리중 상태에서 "사용자 답변 대기" 등 지연 사유가 걸리면 SLA 타이머가 자동으로 정지되고, 사유 해소 시 재개

**참고 프로토타입:** 이미 만들어둔 정적 HTML 목업이 `/mnt/user-data/outputs/itsm_renewal_mockup.html`에 있어. 화면 구조와 인터랙션(상태 필/그룹핑, 드로어, 벌크 액션, SLA 정지 표시 등)을 참고해서 React 컴포넌트 구조를 잡아줘. 디자인 톤(다크 네이비 배경, 상태별 컬러 코딩)도 유지해줘.

---

## 2. 프로젝트 구조 (단일 프로젝트 방식 — 확정)

프론트/백엔드를 별도 레포로 분리하지 않고, **하나의 ASP.NET Core 프로젝트 안에 React(Vite)를 붙이는 구조**로 간다. `Microsoft.AspNetCore.SpaServices` 같은 구식 템플릿은 쓰지 말고, 직접 빌드 파이프라인을 구성해줘.

```
ItsmRenewal/
├── ItsmRenewal.sln
├── CLAUDE.md
├── .claude/
│   └── agents/
├── src/
│   └── ItsmRenewal.Api/
│       ├── Controllers/
│       ├── Hubs/
│       ├── Services/
│       ├── Data/
│       │   ├── AppDbContext.cs
│       │   └── Migrations/
│       ├── Domain/            ← 엔티티, enum
│       ├── ClientApp/         ← React + TS + Vite (이 프로젝트 내부에 위치)
│       │   ├── src/
│       │   │   ├── features/
│       │   │   │   ├── board/
│       │   │   │   ├── ticket-detail/
│       │   │   │   └── comments/
│       │   │   ├── api/
│       │   │   ├── App.tsx
│       │   │   └── main.tsx
│       │   ├── package.json
│       │   └── vite.config.ts
│       ├── wwwroot/           ← React 빌드 산출물 복사 대상 (gitignore 처리)
│       ├── Program.cs
│       ├── appsettings.json
│       └── ItsmRenewal.Api.csproj
└── tests/
    └── ItsmRenewal.Api.Tests/
```

**.csproj 빌드 타겟**: Release 빌드 시 `ClientApp`에서 `npm install` → `npm run build` → 결과물을 `wwwroot`로 복사하도록 MSBuild Target을 구성해줘. `Program.cs`에는 `UseDefaultFiles()` + `UseStaticFiles()` + `MapFallbackToFile("index.html")`로 SPA 라우팅 폴백을 처리해줘.

**개발 모드**: `dotnet run`(API, 예: `localhost:5001`)과 `npm run dev`(Vite, 예: `localhost:5173`)를 따로 띄우고, `vite.config.ts`에 `/api` 프록시를 API 포트로 연결해줘. HMR이 살아있어야 해.

**⚠️ 프로덕션 배포 형태 (중요, 명확히 할 것)**: 배포 시에는 **Kestrel(ASP.NET Core) 프로세스 단 하나만** 뜬다. Vite는 순수 정적 산출물(`index.html` + 해시된 JS/CSS 번들)만 만들고, 이게 `wwwroot`에 복사되어 `UseStaticFiles()`로 서빙된다. 즉:
- 프로덕션 서버/컨테이너에 **Node.js 런타임이 필요 없다** (빌드 타임에만 `npm run build`를 위해 필요, 런타임엔 불필요).
- SSR(Next.js 같은)이나 별도의 Node 서버 프로세스는 쓰지 않는다. Vite는 CSR(client-side rendering) 전용 SPA 빌드로만 사용한다.
- `vite.config.ts`의 dev 프록시 설정은 **개발 편의용**일 뿐, 프로덕션 동작과는 무관하다는 걸 코드/주석에 명확히 남겨줘.
- 최종 배포 산출물은 `dotnet publish` 한 번으로 API 바이너리 + wwwroot 정적 파일이 한 폴더에 같이 나와야 한다. 별도의 프론트엔드 빌드/배포 파이프라인은 만들지 않는다.

---

## 3. DB 스키마 (EF Core, PostgreSQL 또는 SQL Server 중 프로젝트 관례에 맞게)

아래 엔티티를 기준으로 `Domain/` 아래 클래스와 `AppDbContext`를 구성하고, 초기 마이그레이션을 생성해줘.

```csharp
public class Ticket
{
    public int Id { get; set; }
    public string TicketNumber { get; set; } = null!;   // "HD-1042"
    public string Title { get; set; } = null!;
    public string Description { get; set; } = null!;

    public int RequesterId { get; set; }
    public User Requester { get; set; } = null!;

    public TicketType Type { get; set; }
    public TicketPriority Priority { get; set; }
    public TicketStatus Status { get; set; }
    public PingPongReason? PingPongReason { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public DateTime? ClosedAt { get; set; }

    public int? DuplicateOfTicketId { get; set; }
    public Ticket? DuplicateOfTicket { get; set; }

    public ICollection<TicketAssignee> Assignees { get; set; } = new List<TicketAssignee>();
    public ICollection<TicketComment> Comments { get; set; } = new List<TicketComment>();
    public ICollection<TicketStatusEvent> StatusEvents { get; set; } = new List<TicketStatusEvent>();
    public ICollection<TicketAttachment> Attachments { get; set; } = new List<TicketAttachment>();
}

public enum TicketType { Hardware, Account, Software, Network }
public enum TicketPriority { Normal, Urgent }
public enum TicketStatus { Received, Triage, InProgress, Resolved, Reopened, Closed }
public enum PingPongReason { UserReply, VendorCheck, ConditionChange, Question }

public class TicketAssignee
{
    public int TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public DateTime AssignedAt { get; set; }
    public bool IsPrimary { get; set; }
}

public class TicketComment
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;
    public int AuthorId { get; set; }
    public User Author { get; set; } = null!;
    public string Body { get; set; } = null!;
    public bool IsInternal { get; set; }
    public DateTime CreatedAt { get; set; }
    public ICollection<CommentMention> Mentions { get; set; } = new List<CommentMention>();
}

public class CommentMention
{
    public int CommentId { get; set; }
    public int MentionedUserId { get; set; }
}

public class TicketStatusEvent
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;
    public TicketStatus? FromStatus { get; set; }
    public TicketStatus ToStatus { get; set; }
    public PingPongReason? PingPongReason { get; set; }
    public bool IsSlaPauseEvent { get; set; }
    public int ChangedById { get; set; }
    public User ChangedBy { get; set; } = null!;
    public string? Reason { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class TicketAttachment
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public string FileName { get; set; } = null!;
    public string BlobUrl { get; set; } = null!;
    public long SizeBytes { get; set; }
    public int UploadedById { get; set; }
    public DateTime UploadedAt { get; set; }
}

public class SlaPolicy
{
    public int Id { get; set; }
    public TicketType Type { get; set; }
    public TicketPriority Priority { get; set; }
    public int FirstResponseHours { get; set; }
    public int ResolutionHours { get; set; }
    public int AutoCloseDaysAfterResolved { get; set; }
}

public class User
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string Department { get; set; } = null!;
    public string? EntraObjectId { get; set; }  // 추후 Entra ID 연동용, 지금은 nullable로 둘 것
}
```

**설계 원칙 (반드시 지켜줘):**
- SLA 정지 누적 시간은 컬럼에 캐싱하지 말고 `TicketStatusEvent`(`IsSlaPauseEvent=true` 이벤트들)에서 계산하는 서비스 메서드로 구현할 것. `TicketService.CalculatePausedDuration(ticketId)` 같은 형태로.
- 댓글과 상태변경 로그는 테이블을 분리하고, API 응답에서만 시간순으로 병합할 것.
- 다중 담당자는 N:M 조인 테이블로, `IsPrimary` 플래그로 목록 뷰의 대표 아바타를 결정.
- 초기 마이그레이션 이후, 개발용 시드 데이터(사용자 5~6명, 티켓 10건 정도, 목업의 HD-1042 등 예시와 유사하게)를 `Data/SeedData.cs`로 만들어줘.

---

## 4. API 설계

### 라우트

```
GET    /api/tickets
GET    /api/tickets/{id}
POST   /api/tickets
PATCH  /api/tickets/{id}
PATCH  /api/tickets/{id}/status
POST   /api/tickets/{id}/assignees
DELETE /api/tickets/{id}/assignees/{userId}

GET    /api/tickets/{id}/comments
POST   /api/tickets/{id}/comments

GET    /api/tickets/export?format=xlsx|csv
GET    /api/tickets/export/powerbi

GET    /api/saved-views
POST   /api/saved-views
```

### 목록 조회 쿼리 파라미터

```
GET /api/tickets
  ?status=InProgress,Triage
  &priority=Urgent
  &type=Hardware,Software
  &assigneeId=42
  &pingPongOnly=true
  &slaState=overdue
  &search=배터리
  &groupBy=status
  &sortBy=updatedAt
  &sortDir=desc
  &page=1&pageSize=50
```

응답은 서버에서 그룹핑까지 마쳐서 내려줘 (`groupBy=none`이면 단일 그룹으로):

```json
{
  "groups": [
    { "key": "InProgress", "label": "처리중", "count": 12, "items": [ /* TicketListItemDto */ ] }
  ],
  "totalCount": 32
}
```

### 상태 전이 규칙 (중요 — `PATCH /api/tickets/{id}/status`에서 검증)

```csharp
static readonly Dictionary<TicketStatus, TicketStatus[]> AllowedTransitions = new()
{
    [TicketStatus.Received]   = [TicketStatus.Triage, TicketStatus.InProgress],
    [TicketStatus.Triage]     = [TicketStatus.InProgress],
    [TicketStatus.InProgress] = [TicketStatus.Resolved],
    [TicketStatus.Resolved]   = [TicketStatus.Closed, TicketStatus.Reopened],
    [TicketStatus.Reopened]   = [TicketStatus.InProgress],
    [TicketStatus.Closed]     = [],
};
```

- 허용되지 않는 전이는 400 반환
- `Reopened`로 갈 때는 `Reason` 필수
- `Resolved`로 바뀌는 순간 `ResolvedAt` 세팅
- `PingPongReason`이 설정/해제될 때마다 `TicketStatusEvent`에 `IsSlaPauseEvent=true`로 기록

### 자동 종료 배치

`BackgroundService`로 주기적으로 `Resolved` 상태이면서 `ResolvedAt`이 `SlaPolicy.AutoCloseDaysAfterResolved`를 초과한 티켓을 찾아 `Closed`로 전환하는 잡을 만들어줘. (실제 배포 시엔 Hangfire나 Quartz.NET 도입을 고려할 수 있다고 CLAUDE.md에 메모만 남겨두고, 지금은 간단한 `IHostedService`로 구현.)

### Controller/Service 계층 분리

컨트롤러는 얇게 유지하고, 도메인 로직(상태 전이 검증, SLA 계산)은 `Services/`에 위치시켜줘. DTO는 `Contracts/` 또는 `Dtos/` 폴더로 분리.

---

## 5. React 프론트엔드

- Vite + React + TypeScript + Tanstack Table/Query + shadcn/ui + Tailwind CSS + Redux 조합으로 SPA 구성
- 라우팅: React Router (게시판 페이지 하나로 시작, 추후 확장 고려)
- 서버 상태: TanStack Query (react-query) — `/api/tickets` 폴링 또는 나중에 SignalR로 대체할 걸 감안해서 훅으로 감싸줘
- **테이블: TanStack Table**로 처음부터 구현 (필터/그룹핑/정렬 요구사항이 핵심 기능이라, 나중에 도입하지 말고 처음부터 이걸 기반으로 게시판 로직을 짤 것)
- **UI 컴포넌트: shadcn/ui** (Tailwind + Radix 기반). npm 패키지 설치가 아니라 `npx shadcn add <component>`로 컴포넌트 소스를 프로젝트에 직접 복사해오는 방식이니, 이렇게 생성된 컴포넌트는 `ClientApp/src/components/ui/`에 위치시키고 프로젝트 코드로 취급해서 자유롭게 커스터마이징해도 된다.
  - 사용할 shadcn/ui 컴포넌트 예시: `Button`, `Badge`(상태 뱃지), `Dialog`/`Sheet`(드로어), `DropdownMenu`(필터·그룹·정렬 드롭다운), `Select`, `Checkbox`, `Avatar`, `Tabs`(저장된 뷰), `Tooltip`
  - 색상 토큰은 `docs/design-tokens.md`(별도 문서)의 매핑을 따라 `ClientApp/src/index.css`(또는 `globals.css`)의 CSS 변수로 설정할 것. 임의로 색을 새로 정의하지 말고 반드시 이 토큰 문서를 참조해줘.
- 스타일: Tailwind CSS — 목업의 화이트 테마 톤을 `docs/design-tokens.md` 기준으로 이식
- 폴더는 기능 단위(`features/board`, `features/ticket-detail`, `features/comments`)로 분리하고, `components/ui/`는 shadcn 컴포넌트 전용, 공용 API 클라이언트는 `api/`에 axios 또는 fetch 래퍼로

**1차로 만들 화면:**
1. 게시판 목록 (TanStack Table 기반 필터/그룹/정렬 UI, 실제 API 연동은 mock 데이터로 우선 동작하게)
2. 티켓 상세 드로어 (shadcn `Sheet` 컴포넌트로 — 담당자, 상태+핑퐁 사유, 해결 후 재오픈/종료 박스, 댓글 타임라인)
3. 벌크 액션 바

목업 파일(`/mnt/user-data/outputs/itsm_renewal_mockup.html`)은 **레이아웃/정보구조/인터랙션 흐름 참고용**으로만 쓰고, CSS는 그대로 가져오지 말 것 — 색상은 `docs/design-tokens.md`, 컴포넌트는 shadcn/ui 것을 우선 사용하고, 목업에만 있고 shadcn에 없는 요소(상태 뱃지의 컬러 코딩, 아바타 스택 등)만 커스텀 컴포넌트로 만들어줘.

---

## 6. 서브에이전트 구성

`.claude/agents/`에 아래 서브에이전트들을 정의 파일로 만들고, 이후 이 프로젝트의 스캐폴딩 작업을 해당 에이전트들에게 위임해서 진행해줘. 각 에이전트는 자기 담당 영역 외의 코드는 직접 수정하지 않는 걸 원칙으로 해줘.

**`backend-architect`**
- 담당: `src/ItsmRenewal.Api`의 Controllers, Services, Domain, Data(EF Core)
- 역할: 위 3, 4번 섹션대로 도메인 모델·마이그레이션·API 컨트롤러를 구현
- 도구: 파일 읽기/쓰기, bash(dotnet CLI 실행)

**`frontend-architect`**
- 담당: `src/ItsmRenewal.Api/ClientApp` 전체
- 역할: 5번 섹션대로 React 프로젝트 구성 (Vite + TypeScript + shadcn/ui + TanStack Table/Query), 목업을 참고한 컴포넌트 구현. 색상은 반드시 `docs/design-tokens.md`를 따를 것
- 도구: 파일 읽기/쓰기, bash(npm/vite CLI 실행)

**`build-integration`**
- 담당: `.csproj` 빌드 타겟, `vite.config.ts` 프록시 설정, `Program.cs`의 정적 파일 서빙 설정
- 역할: 2번 섹션의 빌드 파이프라인 연결이 실제로 동작하는지 검증 (dev 모드, prod 빌드 둘 다)
- 도구: 파일 읽기/쓰기, bash

**`db-schema-reviewer`**
- 담당: 리뷰 전용, 코드 작성 안 함
- 역할: `backend-architect`가 만든 스키마/마이그레이션이 3번 섹션의 설계 원칙(SLA 정지 계산 방식, N:M 담당자, 로그/댓글 테이블 분리)을 지켰는지 검토하고 위반 시 지적
- 도구: 파일 읽기만

각 에이전트 정의 파일에는 `name`, `description`(언제 호출되어야 하는지), 담당 범위, 그리고 이 문서의 관련 섹션을 요약해서 컨텍스트로 넣어줘.

---

## 7. CLAUDE.md에 포함할 내용

- 프로젝트 한 줄 설명과 이 문서(섹션 1)의 핵심 요구사항 요약
- 폴더 구조 (섹션 2)
- 개발 환경 실행 방법 (dotnet run + npm run dev 동시 실행 방법, 포트 정보)
- 빌드/배포 방법 (dotnet publish 시 React가 함께 빌드됨을 명시)
- 상태 전이 규칙 다이어그램 또는 표 (섹션 4의 AllowedTransitions)
- 핑퐁/SLA 정지 로직의 설계 의도 (왜 컬럼 캐싱이 아니라 이벤트 소싱 방식인지, 나중에 다른 사람이 "왜 이렇게 짰지"를 이해할 수 있게)
- 서브에이전트 목록과 각자의 담당 범위 (섹션 6)
- "결정 기록" 섹션: 이 프롬프트에 명시 안 돼서 스캐폴딩 중에 임의로 정한 것들(예: PostgreSQL vs SQL Server 중 뭘 골랐는지, 네이밍 컨벤션 등)을 이유와 함께 기록

---

## 8. 지금은 하지 않아도 되는 것 (범위 명시)

아래는 이번 스캐폴딩 범위에서 제외하고, 컨트롤러/서비스에 TODO 주석으로만 남겨줘:

- Entra ID 실제 인증 연동 (지금은 인증 없이 동작, `User` 테이블에 `EntraObjectId`만 nullable로 준비)
- SignalR 실시간 업데이트 (Hub 폴더만 만들어두고 구현은 비워둠)
- Teams/Power BI 실제 연동 (엔드포인트 시그니처만 만들고 내부 로직은 TODO)
- Azure Blob Storage 실제 업로드 (Attachment 엔드포인트는 스텁으로)
- SSR, 별도 Node.js 런타임/서버 — 이 프로젝트는 처음부터 끝까지 "Vite 정적 빌드 + 단일 Kestrel 서버" 구조이며, 이걸 Next.js 등 SSR 프레임워크로 바꾸거나 Node 서버를 추가로 띄우는 방향은 고려하지 않는다
