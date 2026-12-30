# ITSM Renewal

사내 IT 헬프데스크(ITSM) 웹 애플리케이션 리뉴얼. 실사용자(IT팀 상담원) 약 100명, 요청자는 전사 직원.

**핵심 요구사항**
- 게시판형 티켓 목록 (필터 / Group by / Sort)
- Excel, CSV, Power BI로 내보내기
- Teams 알림 연동
- 티켓당 다중 담당자 지정
- 공개 댓글 / 내부 메모 구분 + @멘션
- Resolved 이후 자동종료(D-3) / 재오픈 로직
- 핑퐁 상태 처리: 처리중 상태에서 "사용자 답변 대기" 등 지연 사유가 걸리면 SLA 타이머가 자동 정지, 사유 해소 시 재개

전체 요구사항/설계 스펙의 원본은 `docs/scaffold-request.md`.

**업무 규칙 요약**(상태 전이·SLA·권한·첨부 제한 등 "어떻게 동작하도록 정해져 있는지")은 `docs/systemRule.md`. 규칙을 바꾸면 그 문서도 같이 고칠 것.
 프론트 색상 토큰은 `docs/design-tokens.md`. 화면 레이아웃 참고용 목업은 `docs/itsm_renewal_mockup.html` (CSS는 그대로 가져오지 않고 shadcn/ui + design-tokens 기준으로 이식).

> 스캐폴딩은 `docs/scaffold-request.md`의 페이즈 단위(Phase 1~5)로 진행했고, Phase 1~5 모두 완료됨(2026-08-31). 이 파일은 각 페이즈가 끝날 때마다 갱신했고, 각 페이즈의 상세 진행 내역/검증 결과는 `docs/progress-log.md` 참고. 이후 작업은 이 파일 최신 상태를 기준으로 이어가면 된다.

## 폴더 구조

```
itsm/
├── itsm.slnx
├── CLAUDE.md
├── docs/
│   ├── scaffold-request.md
│   ├── design-tokens.md
│   └── itsm_renewal_mockup.html
├── .claude/
│   └── agents/            ← 서브에이전트 정의 (아래 참고)
├── src/
│   └── Itsm.Api/
│       ├── Features/        ← 기능(프로세스)별 폴더. 각 폴더에 Controller + Service + DTO (2026-12-04 재구성)
│       │   ├── Board/           목록 조회 (필터/정렬/페이징/그룹핑) — GET /api/tickets
│       │   ├── Tickets/         생성·수정·상세 + TicketDetailMapper (상세 DTO 공용 변환)
│       │   ├── StatusWorkflow/  상태 전이 규칙(StatusTransitions) + 핑퐁 사유
│       │   ├── Sla/             SlaCalculator(정지시간·초과 판정) + AutoCloseBackgroundService
│       │   ├── Classification/  티켓 분류(시스템·카테고리) 목록 조회 + 관리자 편집
│       │   ├── Assignees/  Observers/  Attachments/  Comments/  SavedViews/  Me/  Export(Excel/CSV)
│       │   ├── ClientErrors/    화면 오류를 서버 로그로 받는 API
│       │   ├── Admin/           관리자 페이지 API(SLA 정책·전역 설정·관리자 지정·변경 이력) + AdminOnly 필터 + 첫 관리자 부트스트랩
│       ├── Shared/          ← ServiceResult, ApiControllerBase(에러 응답 변환), EnumLabels
│       ├── Hubs/           ← SignalR (Phase 1: 폴더만, 구현은 TODO)
│       ├── Data/
│       │   ├── AppDbContext.cs      (Phase 2에서 생성, Phase 3에서 SavedView 추가)
│       │   └── Migrations/
│       ├── Domain/         ← 엔티티, enum (여러 기능이 공유하므로 기능별로 쪼개지 않음)
│       ├── ClientApp/       ← React + TS + Vite (Phase 4 구현 완료)
│       │   ├── src/
│       │   │   ├── features/    ← 백엔드 Features/와 1:1로 같은 이름 (kebab-case). 각 폴더에 컴포넌트 + api.ts(API 함수+TanStack Query 훅) + types.ts(DTO)
│       │   │   │   ├── board/           (BoardPage/Toolbar/Table/BulkActionBar/AppHeader, boardSlice, mockTickets)
│       │   │   │   ├── tickets/         (TicketDetailDialog — 각 기능 Section을 조립, /tickets/new면 NewTicketForm 작성 모드)
│       │   │   │   ├── status-workflow/ (StatusSection, StatusBadge, statusTransitions)
│       │   │   │   ├── sla/  assignees/  observers/  attachments/  comments/  saved-views/  me/  export/  classification/  users/(UserSearchPopover — 사람 검색)
│       │   │   │   ├── admin/           (/admin 관리자 페이지 — SLA 정책·일반 설정·관리자·변경 이력 탭)
│       │   │   ├── shared/      ← api/(client, enum types, queryKeys, ticketCache), lib/(enumMeta, format, useDebounced), components/(UserAvatar, confirm)
│       │   │   ├── app/         ← Redux store 조립 (슬라이스는 board 하나, 서버 상태는 TanStack Query)
│       │   │   ├── components/ui/     ← shadcn/ui (`npx shadcn add`로 생성, 프로젝트 코드로 취급)
│       │   │   ├── lib/utils.ts       ← shadcn 전용 (components.json 별칭 기준이라 위치 유지)
│       │   │   ├── App.tsx
│       │   │   └── main.tsx
│       │   ├── package.json
│       │   └── vite.config.ts
│       ├── wwwroot/         ← 소스 트리에는 비어있음 — `dotnet publish` 출력 폴더에만 빌드 산출물이 채워짐 (Phase 5, gitignore 대상이나 아직 저장소가 git init 안 됨)
│       ├── Program.cs
│       ├── appsettings.json
│       └── Itsm.Api.csproj
└── tests/
    └── Itsm.Api.Tests/
```

**단일 프로젝트 방식**: 프론트/백엔드를 별도 레포로 분리하지 않고, 하나의 ASP.NET Core 프로젝트(`Itsm.Api`) 안에 React(Vite)를 `ClientApp/`으로 붙인다. `Microsoft.AspNetCore.SpaServices` 같은 구식 템플릿은 쓰지 않고 직접 빌드 파이프라인을 구성했다(Phase 5 완료 — 아래 "빌드/배포 방법" 참고).

## 개발 환경 실행 방법

API와 프론트를 각각 별도 프로세스로 띄운다 (HMR 유지):

```bash
# 터미널 1 — API (반드시 http 전용 "Development" 프로파일로 — 아래 주의사항 참고)
cd src/Itsm.Api
dotnet run --launch-profile Development

# 터미널 2 — 프론트 (기본 localhost:5173)
cd src/Itsm.Api/ClientApp
npm run dev
```

`vite.config.ts`의 `/api` 프록시(`localhost:5012`로 전달)가 API 포트로 요청을 넘겨준다 — 이미 구성되어 있다. React 코드에서는 상대경로 `/api/...`로 fetch하면 되고, 브라우저 입장에서는 전부 `localhost:5173` 단일 origin이라 dev 모드에서도 CORS 설정이 필요 없다.

**주의(2026-08-31 발견)**: `Program.cs`의 `app.UseHttpsRedirection()`은 환경 구분 없이 항상 걸려 있다. `launchSettings.json`의 "Development HTTPS" 프로파일(`https://localhost:7260;http://localhost:5012`)로 API를 띄우면, vite 프록시가 `http://localhost:5012`로 보낸 `/api` 요청이 `https://localhost:7260`로 307 리다이렉트되고, 브라우저가 그 리다이렉트를 그대로 따라가면서 vite 프록시(5173 origin)를 우회해 7260에 직접 접속해버린다(자체 서명 인증서 문제로 사실상 실패). Visual Studio에서 F5로 실행하면 이 "Development HTTPS" 프로파일이 기본으로 선택되기 쉬우므로, dev 모드에서는 항상 위처럼 `--launch-profile Development`(http 5012 단독)로 명시해서 띄울 것 — VS에서 실행할 때도 시작 프로파일 드롭다운을 "Development"로 맞춰야 한다.

## 빌드/배포 방법

프로덕션 배포 시 **Kestrel 프로세스 단 하나만** 뜬다 (Phase 5에서 구성 완료).

- `Itsm.Api.csproj`의 `NpmInstallAndBuildSpaForPublish` 타겟(`AfterTargets="ComputeFilesToPublish"`, `Configuration=='Release'` 조건)이 `dotnet publish -c Release` 시점에만 `ClientApp`에서 `npm install` → `npm run build`를 실행하고, `dist/**`를 `ResolvedFileToPublish`에 직접 얹어서 publish 출력 폴더의 `wwwroot\` 아래로 복사한다. `dotnet build`/`dotnet run`(Debug/Release 무관)에서는 이 타겟 자체가 호출되지 않아 npm이 절대 돌지 않는다 — `ComputeFilesToPublish`가 publish 파이프라인 내부 전용 타겟이기 때문. 소스 트리의 `src/Itsm.Api/wwwroot`에는 아무것도 쓰지 않고 publish 출력 폴더에만 나타난다. 자세한 설계 이유는 `docs/progress-log.md`의 Phase 5 항목 참고.
- Vite는 CSR 전용 SPA 빌드로만 쓴다. SSR(Next.js 등)이나 별도 Node 서버 프로세스는 쓰지 않는다.
- 프로덕션 서버/컨테이너에는 **Node.js 런타임이 필요 없다** (빌드 타임에만 필요).
- `Program.cs`: `UseHttpsRedirection()` 다음 `UseDefaultFiles()` + `UseStaticFiles()`(SPA 정적 파일 서빙), `MapControllers()` 다음 `MapFallback("/api/{**path}", () => Results.NotFound())` + `MapFallbackToFile("index.html")` 순서로 등록. 앞의 `/api/{**path}` 가드가 없으면 `MapFallbackToFile`의 기본 패턴(`{*path:nonfile}`)이 존재하지 않는 API 경로까지 `index.html`(200)로 삼켜버리므로, API 404와 SPA 딥링크 폴백을 분리하기 위해 두 줄로 나눠뒀다.

## 상태 전이 규칙

```
Received   → Triage, InProgress
Triage     → InProgress
InProgress → Resolved
Resolved   → Closed, Reopened
Reopened   → InProgress
Closed     → (전이 불가)
```

- 허용되지 않는 전이는 400.
- **종료(Closed) 티켓은 읽기 전용** (2026-12-28, 사용자 결정): 수정(PATCH 두 개)·담당자 추가·댓글·첨부 추가/삭제를 서비스마다 `Messages.TicketClosed`(400)로 거부하고, 상세 모달은 입력칸을 숨기거나 잠근다(`isClosed`/`readOnly`). **티켓을 바꾸는 API를 새로 만들면 같은 검사를 넣을 것.** 버전 충돌(409)을 먼저 검사하므로 오래된 화면에서 저장하면 충돌로 안내된다. 테스트 `tests/Itsm.Api.Tests/Tickets/ClosedTicketTests.cs`.
- `Reopened`로 갈 때는 `Reason` 필수.
- `Resolved`로 바뀌는 순간 `ResolvedAt` 세팅.
- `PingPongReason` 설정/해제 시마다 `TicketStatusEvent`에 `IsSlaPauseEvent=true`로 기록.

Phase 3에서 구현 완료, 현재 위치는 `Features/StatusWorkflow/StatusWorkflowService.cs`(`UpdateStatusAsync`)와 규칙표 `StatusTransitions.cs`. `Reopened` 전이 시 이전 `ResolvedAt`/`ClosedAt`은 `null`로 리셋한다. `InProgress`를 벗어나는 전이인데 `PingPongReason`이 걸려 있었다면 서버가 자동으로 해제하고 "상태 전이로 인한 SLA 정지 자동 해제" 사유의 재개 이벤트를 남긴다(정지 사유가 남은 채로 다른 상태로 넘어가면 SLA 계산이 영원히 멈추는 걸 방지).

`PATCH /api/tickets/{id}/status` 요청에서 `Status`를 현재 상태와 동일하게 보내면 "실제 상태 전이 없이 `PingPongReason`만 변경"하는 요청으로 처리한다(AllowedTransitions 검증 생략). 이때 서버는 `FromStatus=ToStatus=현재상태`, `IsSlaPauseEvent=true`인 이벤트를 남긴다(시드 데이터의 핑퐁 이벤트와 동일한 패턴). `PingPongReason`을 "명시적으로 null로 지울 것"과 "이번 요청에서 건드리지 않을 것"을 구분하기 위해 `UpdatePingPongReason`(bool) 플래그를 요청 바디에 추가했다 — nullable 필드 하나만으로는 두 의도를 구분할 수 없어서.

## 핑퐁/SLA 정지 로직 설계 의도

SLA 정지 누적 시간을 엔티티 컬럼에 캐싱하지 않고, `TicketStatusEvent`(`IsSlaPauseEvent=true`인 이벤트들)로부터 매번 계산하는 방식(`Features/Sla/SlaCalculator.CalculatePausedDurationAsync(ticketId)`)을 쓴다.

**왜 컬럼 캐싱이 아니라 이벤트 소싱인가**: 캐싱된 누적값은 정지/재개가 반복될 때마다 갱신 로직을 정확히 맞춰야 하고, 버그가 나면 값이 조용히 틀어져도 감지하기 어렵다. 이벤트 로그에서 매번 계산하면 (1) 감사(audit) 목적으로 "언제, 왜 정지됐는지"가 그대로 남고, (2) 계산 로직에 버그가 있어도 재계산만 하면 되며 데이터 자체는 항상 진실을 유지하고, (3) SLA 정책이 바뀌어도 과거 이벤트를 재해석해서 소급 계산할 수 있다. 티켓 수/이벤트 수가 이 시스템 규모(상담원 ~100명)에서는 매번 계산해도 성능 문제가 되지 않는다.

같은 이유로 댓글(`TicketComment`)과 상태변경 로그(`TicketStatusEvent`)도 테이블을 분리하고, API 응답에서만 시간순으로 병합한다 — 각 테이블이 자기 도메인 책임만 지도록.

## 서브에이전트

`.claude/agents/`에 정의된 4개 서브에이전트가 각자 담당 영역 외의 코드는 수정하지 않는 걸 원칙으로 한다:

| 에이전트 | 담당 범위 | 비고 |
|---|---|---|
| `backend-architect` | `src/Itsm.Api`의 Features, Shared, Domain, Data | 도메인 모델·마이그레이션·API 컨트롤러 |
| `frontend-architect` | `src/Itsm.Api/ClientApp` 전체 | React + shadcn/ui + TanStack, 색상은 `docs/design-tokens.md` 준수 |
| `build-integration` | `.csproj` 빌드 타겟, `vite.config.ts` 프록시, `Program.cs` 정적 파일 서빙 | dev/prod 두 모드 다 동작 검증까지 담당 |
| `db-schema-reviewer` | 리뷰 전용, 코드 작성 안 함 | backend-architect의 스키마가 섹션 3 설계 원칙을 지켰는지 검토 |

## 결정 기록

프롬프트(`docs/scaffold-request.md`)에 명시되지 않아서 스캐폴딩 중 임의로 정한 것들:

- **프로젝트/네이밍**: 문서 예시는 `ItsmRenewal`이지만, 이 저장소에는 이미 `itsm.slnx` + 빈 `itsm` webapi 스캐폴드가 있었기 때문에 사용자 확인 하에 `Itsm` 네이밍을 그대로 유지했다 (`Itsm.Api`, `Itsm.Api.Tests`). 문서 내 `ItsmRenewal.*` 표기는 전부 `Itsm.*`로 대응해서 읽으면 된다.
- **src/ + tests/ 분리**: 문서 섹션 2의 구조를 그대로 따라 솔루션 루트에 `src/Itsm.Api`(본체)와 `tests/Itsm.Api.Tests`(테스트)를 분리했다. 솔루션은 `itsm.slnx` 하나이고 그 안에 두 프로젝트가 등록되어 있다 (`dotnet build itsm.slnx`로 한 번에 빌드됨).
- **테스트 프레임워크**: 문서에 명시가 없어 .NET 기본값인 xUnit(`dotnet new xunit`)으로 스캐폴드했다.
- **.NET 버전**: 기존 스캐폴드가 이미 `net10.0`으로 생성되어 있어 그대로 유지했다.
- **DB 종류(PostgreSQL vs SQL Server)**: SQL Server로 결정 (Phase 2, 2026-08-13). 로컬 개발은 `(localdb)\MSSQLLocalDB` 사용 — 별도 DB 서버 설치 없이 Windows 개발 환경에서 바로 동작. `Microsoft.EntityFrameworkCore.SqlServer` provider. **주의(Phase 5에서 발견, 2026-08-31)**: `appsettings.json`(base)에 LocalDB 연결 문자열이 이미 채워져 있다 — 원래 의도는 "배포 환경이 정해질 때까지 비워둠"이었는데 어느 시점(Phase 2~3 추정, 정확한 시점 불명)에 실수로 base에 들어간 것으로 보인다. **실제 배포 환경이 정해지면 이 값을 반드시 운영 DB 연결 문자열로 교체할 것** — LocalDB 연결 문자열을 프로덕션에 그대로 두면 안 된다.
- **TicketAssignee 대표 담당자 유일성**: `IsPrimary=true`인 행이 티켓당 최대 1개만 존재하도록 DB 레벨 유니크 필터 인덱스(`IX_TicketAssignee_OnePrimaryPerTicket`, 조건 `[IsPrimary] = 1`)를 추가했다. 문서에 명시된 요구사항은 아니지만 "IsPrimary로 대표 아바타를 결정한다"는 설계를 애플리케이션 버그로부터 보호하기 위해 Phase 2에서 임의로 추가. **Phase 3 주의사항**: 대표 담당자를 교체할 때 기존 행의 `IsPrimary`를 먼저 `false`로 내린 뒤 신규 행을 `true`로 올리는 순서(같은 트랜잭션 내)로 처리해야 이 유니크 인덱스와 충돌하지 않는다.
- **마이그레이션 안의 직접 SQL은 `SqlDeferred()`로** (2026-12-30): `migrationBuilder.Sql()`을 그대로 쓰면 `database update`는 되는데 `dotnet ef migrations script`로 뽑은 SQL은 "Invalid column name"으로 실패한다(SQL Server가 배치를 통째로 먼저 컴파일해서 같은 배치에서 추가한 열을 못 찾음). `Data/Migrations/MigrationBuilderExtensions.SqlDeferred`가 `EXEC(N'...')`로 감싸 해결한다. **새 마이그레이션에서도 이걸 쓸 것.** 운영용 스크립트: `dotnet ef migrations script --idempotent -o itsm.sql --project src/Itsm.Api` → `sqlcmd -b -I -f 65001 -i itsm.sql`(`-b` 첫 오류에서 중단, `-I` 필터 인덱스에 필요, `-f 65001` 한글).
- **Hangfire/Quartz.NET 도입 메모**: 자동 종료 배치는 지금은 간단한 `IHostedService`로 구현 (Phase 3). 실제 배포 시엔 Hangfire나 Quartz.NET 도입을 고려할 수 있음 — 지금은 메모만.
- **PingPongReason 변경 엔드포인트 위치** (Phase 3, 2026-08-14): 별도 엔드포인트를 만들지 않고 `PATCH /api/tickets/{id}/status` 하나에 얹었다. `UpdateTicketStatusRequest`에 `PingPongReason`(nullable)과 `UpdatePingPongReason`(bool, "이번 요청에서 이 필드를 건드릴지" 여부)을 함께 둬서 "상태 전이 + 핑퐁 사유 변경"을 한 번의 요청으로 처리할 수 있게 했다(예: `InProgress`로 들어오면서 동시에 정지 사유를 걸 수 있음). 상태 전이 이벤트와 핑퐁 정지/재개 이벤트는 로직상으로는 같은 트랜잭션(같은 `SaveChanges` 호출) 안에서 처리하지만, `TicketStatusEvent` 로우는 여전히 서로 별개로 기록한다(하나의 이벤트에 두 의미를 섞지 않음).
- **"누가 했는지"(행위자) 필드** (Phase 3에는 요청 바디로 받았음 → 2026-12-07에 서버의 현재 로그인 사용자로 전환): 상태 변경 행위자, 댓글 작성자, 저장된 뷰 소유자, 티켓 등록자(Creator)는 요청 바디로 받지 않고 컨트롤러가 `ApiControllerBase.GetCurrentUserAsync()`(→ `ICurrentUser`)로 얻어 서비스에 넘긴다. 반면 **요청자(`RequesterId`)와 담당자/참조자는 사람이 직접 골라 지정하는 값**이라 바디로 받는다 — 아래 "현재 로그인 사용자" 참고.
- **대표 담당자(`IsPrimary`)가 빠지면 자동 승격**: 대표 담당자를 목록에서 빼면 다른 담당자가 대표가 된다(지금은 상세 모달 저장의 `AssigneeSync`: 요청의 `IsPrimary` 표시 → 기존 대표 → 첫 항목 순, 화면에선 남은 첫 담당자를 대표로 올림). 처음엔 `DELETE .../assignees/{userId}`가 `AssignedAt`이 가장 이른 사람을 승격했으나 그 API는 2026-12-14에 삭제. 문서에 명시된 요구사항은 아니지만, 목록 뷰 대표 아바타가 비지 않게 하려는 임의 판단.
- **SLA 초과(`IsOverdue`) 계산 방식**: `SlaPolicy.ResolutionHours`와 비교할 "경과 시간"은 `(기준시각 - CreatedAt) - CalculatePausedDuration`으로 계산한다. `Closed` 티켓은 더 이상 추적하지 않고(`false`), `Resolved` 티켓은 `ResolvedAt` 기준(제때 해결했는지), 그 외(진행중/재오픈)는 현재 시각 기준으로 판단한다. **해결됨 → 재오픈 사이의 시간은 정지 시간에 포함해 뺀다**(2026-12-28, 사용자 결정 — 전엔 1시간 만에 해결한 티켓을 99시간 뒤 재오픈하면 바로 초과로 표시됐음): `SlaCalculator`가 상태 전이 이벤트에서 구간을 매번 계산하고, 상세의 "SLA 정지 누적"에도 들어간다. 0부터 다시 세지 않는 이유는 해결 → 재오픈만으로 목표 시간이 초기화되기 때문. 테스트 `tests/Itsm.Api.Tests/Sla/ReopenedSlaTests.cs`. 문서에 계산식이 명시돼 있지 않아 임의로 정한 것 — SLA 정책이 더 구체화되면 재조정이 필요할 수 있다.
- **SLA·자동 종료는 주말·공휴일을 세지 않음** (2026-12-30, 사용자 결정): 하루는 24시간으로 세고(근무시간 개념 없음) 토·일요일, 한국 공휴일, 관리자가 추가한 휴일은 하루 전체를 뺀다. 날짜 경계는 요청자 위치와 상관없이 한국 시간(+9).
  - 계산은 `Features/Sla/WorkingCalendar.Elapsed(from, to)` 하나로 한다. 경과 시간뿐 아니라 **정지 시간(핑퐁, 해결됨 → 재오픈)도 같은 달력**으로 센다 — 한쪽만 빼면 주말에 걸친 정지가 두 번 빠진다. SLA 시간을 새로 계산하는 코드에서 `DateTime`끼리 직접 빼지 말 것. 화면의 "SLA 정지 누적"도 쉬는 날을 뺀 값.
  - 기본 공휴일은 DB가 아니라 코드(`Features/Sla/KoreanHolidays`)가 연도별로 계산한다(음력은 `KoreanLunisolarCalendar`, 대체공휴일 규칙 포함, 2026~2050년). 매년 등록할 필요가 없게 하려고. 2026년부터 공휴일이 된 노동절·제헌절 포함. **법이 바뀌면 이 파일을 고칠 것.** 선거일·임시공휴일은 규칙으로 정해지지 않아 관리자가 추가한다.
  - 추가 휴일은 `Holiday` 테이블(마이그레이션 `AddHoliday`), 관리자 페이지 "휴일" 탭(`Features/Admin/HolidayService`, 프론트 `HolidayPanel`). 변경 이력 Category `Holiday`. 정책처럼 진행 중·해결됨 티켓에 바로 적용된다.
  - 테스트 `tests/Itsm.Api.Tests/Sla/WorkingCalendarTests.cs`, `HolidayTests.cs`. SLA 테스트에서 "N시간 전"은 `WorkingTime.HoursAgo`를 쓸 것(실행하는 요일에 따라 결과가 달라지지 않게).
- **목록 조회 페이징/그룹핑** (2026-12-17 변경): `GET /api/tickets`는 필터링 → 정렬(같은 값은 `Id` 내림차순으로 고정) 다음에, **Group by가 없으면 페이지 번호**(`page`/`pageSize`), **있으면 그룹별 "더 보기"**로 나눈다. 그룹 모드에서는 `Features/Board/BoardGrouping`이 전체 목록을 그룹으로 나눠 그룹마다 앞 `groupSize`건(기본 10)만 주고, 그룹 `count`는 잘리기 전 전체 건수다. "더 보기"로 펼친 그룹은 `groupLimits=Received:30,unassigned:50`(그룹 key:건수, 최대 500)로 그 그룹만 더 받는다 — 한 번의 요청이라 30초 폴링도 1회. 그룹 순서는 상태=처리 흐름 순, 시스템·카테고리=관리자가 정한 순서(key는 id), 담당자=미배정 먼저 후 이름순(대표 담당자 기준), 빈 그룹은 내려주지 않는다. 프론트는 `boardSlice.groupLimits`(조회 조건이 바뀌면 비움)에 펼친 건수를 두고, 한 번에 20건씩 늘린다. **예전(페이지 안에서만 그룹핑)을 바꾼 이유**: 큰 그룹 하나(예: 접수 50건 초과)가 1페이지를 다 차지하면 다른 상태가 첫 화면에 안 보이고, 머리글 건수도 페이지 안 건수라 틀렸다. 필터(`status/systemId/categoryId/assigneeId/pingPongOnly/search`)는 SQL에서, `slaState=overdue` 필터·정렬·그룹핑은 인메모리에서 처리한다(이 규모에서는 성능 문제 없음 — 핑퐁/SLA 정지 로직 설계 의도 절 참고).
- **게시판 기본 조회에서 오래된 종료 티켓 제외** (2026-12-22, 사용자 결정): 목록 조회가 필터에 맞는 티켓을 전부 읽은 뒤 메모리에서 정렬·그룹핑하는 구조라, 종료 티켓이 쌓일수록 30초 폴링마다 부하가 커진다. 그래서 `GET /api/tickets`는 기본으로 **종료(Closed) 티켓 중 `ClosedAt`(없으면 `UpdatedAt`)이 7일 이내인 것만** SQL에서 거르고(`TicketListQuery.RecentClosedDays`), `includeAllClosed=true`이거나 **검색어(`search`)가 있을 때**는 전부 준다(검색은 SQL에서 먼저 걸러 맞는 티켓만 읽으므로 부하가 거의 없고, 예전 티켓을 번호·제목으로 찾을 수 있어야 해서 — 사용자 결정). 화면은 빠른 뷰 **"종료"** 탭(`status=Closed` + `includeAllClosed`)과 **"내 요청"** 탭(2026-12-29, 사용자 결정 — 한 사람 티켓이라 양이 적음)에서만 true — 나머지 탭·상태 필터·저장된 뷰는 검색어가 없으면 7일 제한(저장된 뷰 JSON의 `includeAllClosed`, 없으면 false). 검색 대상은 제목·티켓 번호(부분 일치)뿐이고 본문은 검색하지 않는다. 7일은 지금 코드 상수 — 바꾸고 싶어지면 `AppSettingDefinitions`에 설정 한 줄로 옮기면 된다. 테스트 `tests/Itsm.Api.Tests/Board/RecentClosedFilterTests.cs`.
- **Excel/CSV 내보내기** (2026-12-22, 범위·컬럼은 사용자 결정): 백엔드 `Features/Export`, 프론트 `features/export`.
  - **대상 = 게시판에서 지금 보이는 조건 그대로**, 페이지·그룹 "더 보기" 제한 없이 전부(종료 7일 규칙도 같음). 이를 위해 `BoardService`를 "필터→정렬"(`GetRowsAsync`, 티켓 엔티티 + 목록 DTO를 `BoardRow`로 반환 — 내보내기는 목록 DTO에 없는 부서·담당자 전원·종료 시각도 씀)과 "페이징·그룹핑"(`GetTicketListAsync`)으로 나눴고, 쿼리스트링 파싱은 `Board/TicketListQueryParams`(`[FromQuery]` 복합 바인딩)로 옮겨 두 컨트롤러가 함께 쓴다. 프론트도 `board/api.ts`의 `ticketFilterParams()`를 공유. **게시판에 새 필터를 추가하면 내보내기에도 자동으로 적용된다.** 파싱 오류 응답이 문자열 → `{ message }`로 바뀌었다.
  - 선택한 티켓 내보내기(일괄 작업 바, Excel만)는 `ids=1,2,3` — 필터는 무시하고 정렬만 따르며 종료 7일 규칙도 적용하지 않는다(`TicketListQuery.Ids`).
  - 컬럼(`TicketExportTable.Build`): 번호·제목·상태·지연 사유·시스템·카테고리·요청자·소속(요청자 회사)·요청자 부서·대표 담당자·담당자 전원(대표 먼저)·생성/수정/해결/종료 시각·SLA 초과. 본문 제외. 머리글·상태·지연 사유는 요청 언어(`Accept-Language`, `EnumLabels.Status/PingPong`). 시각은 **내보내는 사람의 `User.TimeZone`**(없으면 `Notifications:TimeZone`)으로 바꾸고 머리글에 `(GMT+9)`. 컬럼을 바꾸면 이 메서드와 `docs/systemRule.md` 12장만 고치면 된다.
  - 형식(`ExportWriters.cs`): xlsx는 ClosedXML(MIT — EPPlus는 상용 라이선스라 제외), 머리글 고정·자동 필터·시각은 날짜 셀. csv는 UTF-8 BOM + RFC 4180 + 수식 주입 방지(`=`,`+`,`-`,`@`,탭,CR로 시작하면 `'` 접두). 파일 이름 `ITSM-tickets-yyyyMMdd-HHmm.xlsx`(내보내는 사람 시간대).
  - 권한: 로그인 사용자 누구나(게시판 조회와 같은 범위). 행 수 제한 없음 — 메모리에서 파일 전체를 만들므로 수만 건 이상이 되면 스트리밍·상한을 고려.
  - 프론트는 `shared/api/client.ts`의 `apiDownload()`(fetch → blob → 다운로드, 401·오류는 apiFetch와 같게)로 받는다. 주소로 바로 이동하지 않는 이유: 오류 시 JSON 화면이 열리고 `Accept-Language`를 못 붙여서. 진행 토스트는 `features/export/runExport.ts`.
  - 테스트 `tests/Itsm.Api.Tests/Export/TicketExportTests.cs`.
- **`SavedView` 엔티티 추가** (Phase 3): 문서에 스키마가 없어서 최소 형태로 새로 만들었다 — `Id, Name, OwnerUserId(FK), FiltersJson(string), CreatedAt`만 두고, 필터 조합 자체는 파싱/검증하지 않고 JSON 문자열째로 저장/반환한다(프론트의 쿼리 파라미터 구조를 서버가 알 필요 없게). 마이그레이션명 `AddSavedView`.
- **티켓 번호(`TicketNumber`) 채번 방식**: `HD-`  접두사 뒤 숫자 중 현재 존재하는 최댓값 + 1로 생성한다(`Features/Tickets/TicketService.GenerateTicketNumberAsync`). 처음엔 동시 생성 락이 없어서 10건을 동시에 등록하면 8건이 유니크 인덱스 위반(500)이었다. 2026-12-24부터 등록 트랜잭션 안에서 SQL Server 앱 잠금(`sp_getapplock`, `LockTicketNumberingAsync`, 대기 최대 10초)을 잡고 번호 확인 → 티켓·최초 상태 이벤트 저장까지 한 건씩 처리한다. DB 시퀀스를 쓰지 않은 이유: 롤백·재시작 때 번호가 건너뛰고 마이그레이션이 필요해서. **다른 곳에서 티켓을 만들게 되면 `CreateTicketAsync`를 거칠 것.** 테스트 `tests/Itsm.Api.Tests/Tickets/TicketNumberTests.cs`.
- **시각은 UTC로 저장, 응답은 `Z` 포함** (2026-12-07): 서버는 `DateTime.UtcNow`로 저장하지만 SQL Server `datetime2`가 `Kind`를 보존하지 않아 응답에 `Z`가 빠졌고, 브라우저가 이를 KST로 해석해 9시간 이르게 표시됐다. `AppDbContext.ConfigureConventions`에서 모든 `DateTime`/`DateTime?`을 읽을 때 `Kind=Utc`로 지정하는 변환기를 걸어 해결했다(스키마 변경 없음). 새 엔티티에도 자동 적용되며, 서버 코드에서는 `DateTime.Now` 대신 항상 `DateTime.UtcNow`를 쓸 것. 표시할 때 시간대 변환은 브라우저가 OS 시간대로 한다(미국 PC면 미국 시간). 표시 **형식**은 `shared/lib/format.ts`가 `Intl` API(`DateTimeFormat`/`RelativeTimeFormat`/`NumberFormat`/`ListFormat`)로 만들며, 로케일은 `shared/lib/locale.ts`의 `getLocale()` = `<html lang>`(지금 `index.html`에 `ko` 고정)을 따른다 — 다국어 메시지를 붙일 때 언어 변경 시 `document.documentElement.lang`만 같이 바꾸면 날짜 형식도 따라간다. 한국어는 24시간제(`hourCycleFor`). "1시간 미만"처럼 Intl로 못 만드는 문구는 i18n 메시지로 옮길 것. 서버가 시각을 문자열로 만드는 곳(알림 메일, 나중의 내보내기·Teams 알림)은 **받는 사람의 `User.TimeZone`**을 쓴다(아래 "사용자 시간대").
- **enum JSON 직렬화**: `Program.cs`에 `JsonStringEnumConverter`를 등록해서 API 요청/응답의 enum이 숫자가 아니라 `"InProgress"` 같은 문자열로 오가도록 했다. 쿼리스트링의 콤마 구분 리스트(`status=InProgress,Triage`)는 모델 바인딩으로 자동 변환되지 않아 컨트롤러에서 수동 파싱한다.
- **자동 종료 배치의 "행위자"**: `AutoCloseBackgroundService`가 남기는 `TicketStatusEvent.ChangedById`는 무인 액션이지만 FK가 필수라 전용 시스템 계정 없이 "대표 담당자 → 첫 담당자 → 요청자" 순으로 대체한다. Entra ID 연동 이후 전용 시스템 계정 도입을 고려할 것(TODO 주석으로 표시).
- **`ClientApp/ClientApp.esproj` (VS 편집기 지원 전용, 2026-12-08)**: `Itsm.Api.csproj`가 `ClientApp\**`를 아이템에서 전부 Remove하고 있어서, Visual Studio가 .ts/.tsx를 "기타 파일"로 열고 tsconfig를 못 읽어 전부 빨간 줄(실제 `tsc -b`는 에러 0)이 떴다. JavaScript SDK 프로젝트(`.esproj`)를 `itsm.slnx`에 추가해 해결. `ShouldRunNpmInstall`/`ShouldRunBuildScript`=false라 빌드 때 npm이 돌지 않고, 배포 파이프라인(csproj publish 타겟)도 그대로다. **VS를 "폴더 보기"로 열면 `.esproj`를 읽지 않아 빨간 줄이 다시 뜰 수 있다**(2026-12-14) — 솔루션(`itsm.slnx`)으로 한 번 열었다가 폴더 보기로 돌아가면 해결됐다. 이때도 실제 `tsc -b`는 에러 0이라 코드 문제가 아니다.
- **TanStack Table v9 채택** (Phase 4, 2026-08-31): 설치 시점 최신 버전이 v9라 scaffold 문서의 v8 예시(`useReactTable`/`getCoreRowModel()`)와 API가 다름 — `tableFeatures()` 레지스트리 방식으로 구현하고 `rowSelectionFeature`만 등록했다. 정렬/필터/그룹핑은 TanStack 기능을 쓰지 않고 서버 결과를 그대로 렌더링만 한다(서버가 이미 필터/정렬/그룹핑을 하므로 — 위 "목록 조회 페이징/그룹핑 순서" 결정과 일관되게 테이블은 컬럼 렌더링+행선택만 담당).
- **Tailwind v4 CSS-first 설정** (Phase 4): `tailwind.config.ts` 파일 자체가 없다 — v4는 `src/index.css`의 `@theme inline` 블록에서 토큰을 정의한다. `docs/design-tokens.md`의 예시가 v3(`tailwind.config.ts`) 문법이라 그대로 옮기지 않고 v4 문법으로 이식했으니, 새 상태/우선순위 토큰을 추가할 때는 `index.css`를 고쳐야 한다.
- **사람 고르기 = 회사 디렉터리(Graph) 이름 검색** (2026-12-21, 처음엔 Phase 4의 mock 사용자 6명 하드코딩): 요청자(새 티켓)·담당자·참조자·게시판 일괄 담당자 지정은 공용 `features/users/UserSearchPopover.tsx`로 이름을 검색해 고른다. 새 티켓의 요청자는 검색어를 치기 전에 **나**를 먼저 보여 준다(`suggestions` prop — 열고 Enter면 나, 대리 접수면 이름 검색). 공개 댓글 @멘션도 같은 검색을 쓴다(`CommentComposer` — "@"만 치면 이 티켓 담당자, 글자를 치면 디렉터리 검색, 디렉터리 사람을 고르면 그때 ITSM 사용자로 등록). 내부 메모 멘션은 여전히 그 티켓 담당자만. 보낼 때 본문에 `@이름`이 남아 있는 사람만 멘션으로 보낸다(이름 바로 뒤가 글자·숫자면 다른 이름의 앞부분으로 보고 제외). 예전 `shared/api/mockUsers.ts`는 삭제.
  - 백엔드 `Features/Users`: `GET /api/users/search?q=` → `GraphUserDirectory`가 Graph `$search="displayName:q"`(사용 중·Member 계정만, 최대 20명, `ConsistencyLevel: eventual`). **이름 단어의 앞부분 일치**라 "김진"은 찾지만 "진운"은 못 찾는다. 결과에 이미 ITSM에 있는 사람(oid 또는 이메일 일치)은 `userId`가 붙는다.
  - **고른 사람만 DB에 만든다**: `userId`가 없는 사람을 고르면 화면이 `POST /api/users/directory/{oid}`를 부르고, 서버가 oid로 Graph를 **다시 읽어**(화면 값을 믿지 않음) oid 일치 → 같은 이메일의 oid 없는 사용자에 연결 → 새로 생성 순으로 `User`를 돌려준다. 이때 이름·부서는 디렉터리 값으로 덮어쓴다(이메일은 로그인 매칭용이라 그대로). 이메일은 `mail`, 없으면 UPN. 그 사람이 나중에 로그인하면 `CurrentUser`가 같은 oid로 찾는다.
  - Graph 호출은 `GraphAppClient`(앱 권한, 클라이언트 자격 증명 — 사진과 공용)로, 애플리케이션 권한 **`User.Read.All`** + 관리자 동의 필요. 설정(`AzureAd:TenantId/ClientId/ClientSecret`)이 없거나 Graph가 실패하면 검색은 **DB 사용자 이름·이메일 부분 일치**로 대신하고, 디렉터리 등록은 503.
  - 테스트 `tests/Itsm.Api.Tests/Users/UserDirectoryServiceTests.cs`(가짜 디렉터리).
- **프론트 mock 데이터 스위치**: 게시판은 기본적으로 실제 `GET /api/tickets`를 쓰고(TanStack Query, 30초 폴링), `ClientApp/.env.local`에 `VITE_USE_MOCK_TICKETS=true`를 두면 `features/board/mockTickets.ts`의 mock 데이터로 전환되는 개발자 전용 스위치가 있다(기본 off, `.env.example` 참고).
- **벌크 액션은 단건 API 반복 호출**: 벌크 상태변경/담당자 지정용 전용 엔드포인트가 없어서, 선택된 티켓마다 기존 단건 API(`PATCH .../status` 등)를 `Promise.allSettled`로 반복 호출하고 성공/실패를 토스트로 부분 안내한다.
- **"새 티켓" 생성 = 상세 모달의 작성 모드** (2026-12-07, 처음엔 Phase 4의 별도 `CreateTicketDialog`였음): 생성 후 결국 상세 모달에서 담당자를 지정하게 되므로, 상세 모달 레이아웃 그대로 `/tickets/new` 라우트에서 작성 모드(`features/tickets/NewTicketForm.tsx`)로 연다. 제목·요청 내용·요청자/시스템/카테고리와 함께 **담당자·참조자까지 지정해 한 번의 POST로 생성**하고, 성공하면 `/tickets/{새id}`로 `replace` 이동해 같은 모달이 상세 보기로 바뀐다. 이를 위해 `CreateTicketRequest.Assignees`(선택)를 추가했다 — 티켓과 같은 `SaveChanges`로 저장, `IsPrimary=true`인 첫 항목(없으면 첫 항목)이 대표 담당자, 담당자와 겹치는 참조자는 담당자로만 저장. 담당자 칩 UI는 `features/assignees/AssigneePicker.tsx`로 공용화(상세 모달의 `AssigneeSection`도 이걸 씀). 요청자·담당자는 폼에서 직접 고르고, 등록자(Creator)는 서버가 현재 로그인 사용자로 기록한다.
- **상세 활동 내역 표시** (2026-12-08): 최신순(내림차순)으로 보여주고, 댓글 입력창은 활동 내역 위에 둔다. `전체 / 댓글 / 상태 변경` 필터(건수 표시)가 있고, 최근 20건만 그린 뒤 "이전 활동 더 보기"로 20건씩 펼친다(`features/comments/CommentTimeline.tsx`). 상세 DTO는 여전히 타임라인 전체를 내려주고 **화면에서만 잘라낸다**. 서버 페이징은 상세 응답이 실제로 무거워질 때 도입한다. 그때는 상세 정보의 "등록자"가 타임라인 첫 이벤트(`fromStatus == null`)에서 읽히고 있으므로 DTO 필드로 분리해야 한다.
- **제목·분류·담당자 변경 이력** (2026-12-29): `TicketFieldChange`(마이그레이션 `AddTicketFieldChange`, 값 하나가 바뀔 때마다 한 행)를 남기고, 상세 타임라인에 `Kind="FieldChange"`로 병합한다(활동 내역 "정보 변경" 탭). 기록은 `Features/Tickets/FieldChangeRecorder`가 변경 전후를 비교해 변경과 같은 트랜잭션으로 한다 — 상세 저장(`UpdateTicketAsync`)과 일괄 담당자 지정(`AddAssigneeAsync`)이 씀. **이 필드들을 바꾸는 API를 새로 만들면 같은 식으로 연결할 것.** 값은 id가 아니라 그 시점의 이름. 요청 내용·참조자 변경, 티켓 생성 때 정한 값은 남기지 않는다. 테스트 `tests/Itsm.Api.Tests/Tickets/FieldChangeTests.cs`.
- **동시 수정 충돌 감지 — 최소안** (2026-12-09 구현, 2026-12-10 축소): 목표는 "내가 보는 동안 다른 사람이 바꿨다"를 알려주는 것까지다. 0.001초 단위 경합을 정교하게 다루거나 바뀐 내용 비교·재적용 UI를 두는 것은 이 규모에 과하다고 판단해 뺐다.
  - **버전**: `Ticket.RowVersion`(SQL Server `rowversion`, `IsRowVersion()`, 마이그레이션 `AddTicketRowVersion`). 행이 UPDATE될 때마다 DB가 값을 올린다. 상세 DTO에만 `version`(base64, 클라이언트는 해석하지 않음)으로 노출한다. 목록 DTO와 ETag 헤더에는 없다.
  - **검사**: `PATCH /api/tickets/{id}`와 `PATCH /api/tickets/{id}/status`만 `If-Match: "<version>"`을 받는다. 서비스가 티켓을 읽자마자, 업무 규칙 검사보다 먼저 `Shared/TicketVersion.EnsureMatches`로 비교한다. 다르면 `VersionConflictException`이 난다. 헤더가 없거나 `*`이면 검사하지 않고(필수화 안 함), 형식이 틀리면 400이다. 생성·담당자 추가(일괄 지정)·댓글 API는 받지 않는다.
  - **저장 순간 경합**: 버전이 같아 통과한 뒤 저장 전에 다른 요청이 끼어들면, EF Core가 `WHERE RowVersion = @읽은값`으로 0행을 확인하고 `DbUpdateConcurrencyException`을 던진다. 별도 코드 없이 `IsRowVersion()`만으로 동작한다. 담당자·참조자 변경도 `UpdatedAt`을 바꾸므로 버전이 올라간다.
  - **응답**: 두 예외 모두 `Shared/ConcurrencyConflictFilter`(전역 MVC 필터)가 **409 `{ code: "VersionConflict", message }`**로 바꾼다. 업무 규칙 위반 409(`ServiceErrorType.Conflict`)는 `code` 없이 `{ message }`라 프론트가 `code`로 구분한다.
  - **프론트**: 상세 모달의 "저장"(`TicketDetailDialog` → `useUpdateTicketMutation`)이 보고 있던 `ticket.version`을 `If-Match`로 보낸다(`shared/api/versionConflict.ts`의 `ifMatch()`). 409 `VersionConflict`면(`isVersionConflict()`) 저장 전 편집을 버리고 "다른 사용자가 먼저 수정했어요" 토스트를 띄운 뒤 티켓 쿼리를 다시 불러온다(남의 변경 위에 내 담당자·참조자 전체 목록을 덮어쓰지 않도록). 자동 재시도나 비교 다이얼로그는 없고, 사용자가 최신 화면을 보고 다시 바꾼다. 벌크 상태 변경은 버전을 보내지 않는다(검사 안 함).
  - 남겨 둔 부수 처리: `AssigneeService`는 SaveChanges를 여러 번 해서 트랜잭션으로 묶어 일부만 저장되지 않게 했다. `AutoCloseBackgroundService`는 티켓마다 다시 읽고 따로 저장해서, 충돌하면 그 티켓만 건너뛰고 다음 주기에 재시도한다(예전엔 사용자가 방금 재오픈한 티켓을 Closed로 덮어쓸 수 있었다).
  - 테스트는 `tests/Itsm.Api.Tests/Concurrency`. LocalDB에 실행마다 새 DB(`ItsmTests_xxx`)를 만들고, 저장 순간 경합은 `InterleaveBeforeSaveInterceptor`로 "저장 직전에 다른 컨텍스트가 먼저 수정"을 재현한다.
- **벌크 작업 확인 단계** (Phase 4에 재오픈 사유 입력으로 시작, 2026-12-14에 전체로 확대): `BulkActionBar.tsx`에서 상태 일괄 변경·담당자 일괄 지정을 메뉴에서 고르면 바로 호출하지 않고 확인 다이얼로그("N건에 적용")를 먼저 띄운다. 재오픈이면 같은 다이얼로그에서 사유(필수)를 받는다. 여러 티켓에 한꺼번에 적용되고 나중엔 티켓마다 알림이 나가서 되돌리기 어렵기 때문. 담당자 일괄 지정은 `IsPrimary=false`로 부르는데, `AddAssigneeAsync`는 "추가"로 대표를 빼앗지 않고(이미 대표면 유지) 담당자가 없던 티켓의 첫 담당자는 대표로 만든다(2026-12-14 수정 — 전엔 대표가 풀리거나 대표 없는 티켓이 생길 수 있었다).
- **상세 모달 변경은 "저장" 버튼으로 한 번에** (2026-12-14): 담당자 지정·변경 때 메일 알림을 보낼 예정인데, 고르는 즉시 반영하면 실수로 누른 사람에게도 메일이 가고 한 번 손볼 때 메일이 여러 통 간다. 그래서 상태·지연 사유·담당자·참조자는 화면에만 "저장 전 변경"으로 쌓았다가 하단 저장 바의 **저장**으로 보낸다(**취소**로 버림). 댓글은 원래대로 자체 "등록" 버튼.
  - 프론트 `features/tickets/useTicketEdits.ts`: 서버 값 위에 "바꾼 필드만" 덮어쓰는 방식(상세를 다시 불러와도 손대지 않은 필드는 최신 서버 값). 편집은 티켓 id에 묶여 다른 티켓으로 가면 비워진다. 변경 요약(`summary`)과 저장 불가 사유(`blocker`, 예: 재오픈 사유 없음)를 저장 바에 보여주고, 바뀐 섹션엔 "변경됨" 표시. 저장하지 않고 닫거나 연관 티켓으로 이동하면 확인, 새로고침·탭 닫기는 `beforeunload`. 브라우저 뒤로 가기는 막지 않는다. 섹션(`StatusSection`/`AssigneeSection`/`ObserverSection`)은 이제 서버를 부르지 않는 표시용이다. 재오픈 사유는 `window.prompt` 대신 상태 아래 입력칸. 한 번 저장에 상태는 한 단계만 전이(선택지는 저장된 상태 기준).
  - 서버 `PATCH /api/tickets/{id}`(`TicketService.UpdateTicketAsync`)를 확장: `Status`/`StatusReason`/`UpdatePingPongReason`/`PingPongReason`/`Assignees`(전체 목록)/`Observers`(전체 목록)를 **한 트랜잭션**으로 저장 → 일부만 반영되는 일이 없고, 나중에 알림을 "저장 1번 = 알림 1건"으로 묶을 수 있다. 전부 검사한 뒤 적용하고, 실제로 바뀐 게 없으면 저장하지 않는다(버전·`UpdatedAt` 그대로). 현재 로그인 사용자 필요(상태 이벤트 행위자).
  - 규칙은 한곳에: 상태 전이·핑퐁은 `StatusWorkflow/StatusChange.Apply`(PATCH /status와 공용), 담당자 목록 맞추기는 `Assignees/AssigneeSync`(대표: IsPrimary 표시 → 기존 대표 유지 → 첫 항목, 유니크 인덱스 때문에 제거·강등을 먼저 저장), 참조자는 `Observers/ObserverSync`(담당자인 사람은 참조자에서 뺌 — 참조자를 건드리지 않은 요청에서도 정리). 테스트 `tests/Itsm.Api.Tests/Tickets/TicketSaveTests.cs`.
  - 저장이 성공하면 변경 묶음 하나(`ServiceResult.Changes`)로 알림 메일을 보낸다 — 아래 "알림 메일 — 담당자 지정·해결·재오픈·댓글·멘션".
- **입력값 검사(글자 수·빈 값·모르는 enum)** (2026-12-24): 전엔 DB 오류로 500이 났다. 제한은 서버 `Shared/InputLimits.cs`와 프론트 `shared/lib/inputLimits.ts`에 **같은 값으로** 둔다(제목 300, 요청 내용 20,000, 댓글 10,000, 상태 변경 사유 1,000, 뷰 이름 200 — 요청 내용·댓글 값은 임의로 정함). 서버는 400 `{ message }`, 화면은 보내기 전에 `tooLongMessage()`를 토스트로 띄우고 90%부터 `LengthCounter`를 보인다. 긴 글을 붙여 넣을 때 말없이 잘리지 않도록 이 입력칸들에는 `maxLength`를 걸지 않는다. enum은 문자열만 받는다(숫자 거부). 바디를 읽지 못한 400도 `InvalidModelStateResponseFactory`(Program.cs)가 `{ message }`로 맞춘다. 테스트 `tests/Itsm.Api.Tests/Validation/InputValidationTests.cs`.
- **브라우저 기본 창(`window.confirm/alert/prompt`) 쓰지 않기** (2026-12-14): "localhost:5173 내용:" 문구가 붙고 앱 디자인과 달라서, `shared/components/confirm`의 `useConfirm()`/`usePrompt()`(Promise 반환, shadcn AlertDialog, `main.tsx`의 `ConfirmProvider`가 그림)를 쓴다. `components/ui/alert-dialog.tsx`는 `npx shadcn add`가 button.tsx 덮어쓰기와 엉뚱한 `cn` 패키지 설치를 요구해서 직접 옮겨 적었다. 예외: 새로고침·탭 닫기 경고(`beforeunload`)는 브라우저가 자기 창만 허용해서 그대로다.
- **첨부 = 링크만 (파일을 저장하지 않음)** (2026-12-23, 사용자 결정 — 회사에서 파일을 대부분 SharePoint에 둠): 2026-12-14에 만든 파일 업로드(서버 로컬 폴더 저장, 크기·형식 제한, 내려받기 API, 관리자 설정 `Attachments.MaxFileSizeMB`)를 없애고, 상세 모달 본문의 "첨부 링크" 섹션(`features/attachments/AttachmentSection.tsx`)에서 주소 + 표시 이름(선택)을 받는다. 추가하면 **바로** 저장된다(하단 "저장"과 별개). 백엔드 `Features/Attachments`, 마이그레이션 `AttachmentLinks`.
  - **새 티켓 작성 때도** 넣을 수 있다(`CreateTicketRequest.Attachments`, 티켓과 같은 `SaveChanges`, 추가한 사람 = 등록자). 링크가 하나라도 틀리면 티켓을 만들지 않는다. 입력칸은 `AttachmentLinkForm`으로 상세와 공용, 작성 화면은 `AttachmentLinkPicker`. 입력만 하고 "링크 추가"를 안 누른 링크가 있으면 만들기를 막고 알려 준다.
  - **규칙**(`AttachmentRules`): http/https 절대 주소만(`javascript:`·`file:`·`사용자@호스트` 형태 거부), 2000자까지. SharePoint가 대부분이지만 전부는 아니라서 **도메인은 제한하지 않고**, 화면에 사이트 주소를 함께 보여 준다. 새 탭으로 열고 `noopener noreferrer`.
  - **표시 이름을 비우면** 주소에서 찾는다: `Doc.aspx?file=`, `AllItems.aspx?id=`, `.../이름.xlsx`. SharePoint "링크 복사" 주소(`/:x:/s/...`)에는 파일 이름이 없어 사이트 주소가 이름이 된다(Graph로 이름을 조회하지는 않음).
  - **열람 권한은 SharePoint가 정한다** — ITSM은 링크가 열리는지, 상대에게 권한이 있는지 확인하지 않는다(화면에 안내 문구만).
  - **권한**: 추가는 로그인 사용자 누구나. 삭제는 추가한 사람·그 티켓 담당자·관리자(`AttachmentDto.CanDelete`, 서버도 다시 검사, 아니면 403). 삭제해도 원본 파일은 그대로다.
  - **티켓 버전을 바꾸지 않는다**: `Ticket.UpdatedAt`/`RowVersion`을 건드리지 않아서 다른 사람의 저장 전 편집이 충돌로 버려지지 않는다(댓글과 같은 방식). 활동 내역에도 남기지 않는다.
  - **예전에 올린 파일**: 마이그레이션이 기존 행을 `TicketAttachments_FileBackup` 테이블로 옮긴다(행이 있을 때만 생김, Down이 되살림). 파일 내용은 `App_Data/attachments`에 그대로 있지만 화면에서는 볼 수 없다. 필요 없어지면 둘 다 직접 지울 것.
  - 상세 조회는 컬렉션 Include가 많아 `AsSplitQuery()`를 쓴다.
  - 테스트 `tests/Itsm.Api.Tests/Attachments/AttachmentServiceTests.cs`.

- **알림 메일 — 티켓 생성** (2026-12-14): 티켓이 만들어지면 **등록자·요청자·담당자·참조자 전원**에게 메일(같은 사람은 역할을 합쳐 한 통, 이메일 없는 사람 제외). 백엔드 `Features/Notifications`. 알림 수단은 메일뿐이다(Teams 알림은 하지 않기로 함, 2026-12-22).
  - **발송 방식**: `TicketsController.CreateTicket`이 저장 성공 뒤 `ITicketNotificationService.TicketCreatedAsync`로 메일을 **대기열(`EmailQueue`)에 넣기만** 하고 응답한다. 커밋부터 대기열에 넣기까지는 요청의 `ct` 대신 `CancellationToken.None`을 쓴다(2026-12-28 — 저장 직후 창을 닫으면 티켓만 생기고 메일이 조용히 빠졌음). 다른 알림을 붙일 때도 저장 뒤에는 `ct`를 넘기지 말 것. 테스트 `tests/Itsm.Api.Tests/Notifications/TicketCreatedAfterDisconnectTests.cs`. `EmailDispatchService`(백그라운드)가 MailKit으로 SMTP 발송, 실패하면 30초·2분 뒤 다시 넣어 두 번 더 시도하고 그래도 안 되면 로그만 남긴다. SMTP가 죽어 있어도 티켓 생성은 실패·지연되지 않는다. 서버 재시작 시 못 보낸 메일은 사라진다(이 규모에선 허용 — 필요해지면 DB 발송함 테이블로).
  - **SMTP**: 다른 사내 시스템이 쓰는 SMTP(포트 25, 평문, 계정 인증)를 함께 쓴다. **호스트·계정·비밀번호는 저장소에 넣지 않는다**(GitHub에도 푸시되므로): 개발은 `dotnet user-secrets`(Itsm.Api의 UserSecretsId), 운영은 환경 변수 `Smtp__Host`, `Smtp__UserName`, `Smtp__Password`, `Smtp__FromAddress`. appsettings에는 빈 자리만 있다. 서버가 인증을 지원한다고 할 때만 로그인한다.
  - **켜기**: `Notifications:Email:Enabled`(기본 false) + `Smtp:Host` + `Smtp:FromAddress`가 모두 있어야 보낸다. `Notifications:BaseUrl`이 있으면 "티켓 열기" 링크를 넣는다(개발 `http://localhost:5173`). 시각은 **받는 사람의 시간대**(`User.TimeZone`, 모르면 `Notifications:TimeZone` 기본 Asia/Seoul)로, `2026-12-15 09:30 (GMT+9)`처럼 오프셋을 붙여 표시(2026-12-15).
  - **개발·테스트 안전장치** `Notifications:Email:RedirectTo`: 값이 있으면 모든 알림을 원래 받는 사람 대신 그 주소로만 보낸다(제목·본문에 원래 받는 사람 표시). 시드 사용자 주소(@company.com)나 실제 직원에게 테스트 메일이 가지 않게 개발에서는 반드시 켤 것.
  - 메일 내용(`TicketCreatedContent`): 제목 `[ITSM] 새 티켓 접수 · HD-1040 · 제목`, 맨 위 "○○님은 이 티켓의 담당자입니다", 표(번호·요청자(부서)·시스템·카테고리·담당자·참조자·등록자(요청자와 다를 때)·접수 시각), 요청 내용(1500자까지), "티켓 열기" 버튼. 사용자 입력은 전부 HTML 인코딩, Outlook 호환을 위해 표·인라인 스타일만.
  - 같이 정리: 서버 표시명(`Shared/EnumLabels`, 게시판 그룹 머리글에도 쓰임)을 화면(`enumMeta.ts`)과 같은 문구로 맞췄다(확인중·종료·보통·계정·권한 — 전엔 분류중·종료됨·일반·계정). MailKit이 끌고 오는 `System.Security.Cryptography.Pkcs` 9.0.11에 알려진 취약점이 있어 10.0.16을 직접 참조로 고정했다.
  - 테스트 `tests/Itsm.Api.Tests/Notifications/TicketNotificationTests.cs`(가짜 대기열 — 실제 발송 없음).
- **알림 메일 — 담당자 지정·해결·재오픈·댓글·멘션** (2026-12-28, 사용자 요청. 받는 사람 범위는 임의로 정함): 언제 누구에게 가는지 표는 `docs/systemRule.md` 14장.
  - **흐름**: 서비스가 저장 성공 뒤 `ServiceResult.Changes`(`Shared/TicketChanges`: 새 담당자 id, 바뀐 상태, 사유)를 돌려주고 컨트롤러가 `TicketChangedAsync`에 `CancellationToken.None`으로 넘긴다. **티켓을 바꾸는 API를 새로 만들면 같은 식으로 연결할 것.** 댓글은 `CommentAddedAsync(commentId)`.
  - 규칙: 한 저장·한 댓글에 한 사람 한 통, 그 일을 한 본인은 제외(생성만 예외). 알리는 상태는 해결됨·재오픈뿐이고 자동 종료 배치는 보내지 않는다. 내부 메모는 메일을 만드는 시점의 담당자에게만(`InternalNoteAccess`).
  - 내용은 `TicketUpdatedContent`, 메일 모양·공통 표는 `TicketMailLayout`(생성 메일과 공용, HTML 인코딩도 여기서).
  - 게시판 일괄 작업은 단건 API 반복이라 티켓마다 한 통씩 간다. 많다고 느껴지면 일괄 전용 API로 묶을 것.
  - `POST .../assignees`는 이제 로그인 사용자가 필요하다(지정한 사람 이름을 메일에 쓰려고). 댓글과 멘션은 한 번의 `SaveChanges`로 저장한다.
  - 테스트 `tests/Itsm.Api.Tests/Notifications/TicketUpdateNotificationTests.cs`.
- **다국어(한국어·영어) — 1단계: 화면 문구** (2026-12-15): 해외 법인 직원도 요청자로 쓰므로 영어 화면을 추가했다.
  - `ClientApp/src/shared/i18n`(i18next + react-i18next). 문구는 `locales/en.ts`(키 기준 — 영어는 단복수 `_one`/`_other`)와 `locales/ko.ts`(`LocaleShape<typeof en>` — 키가 빠지면 컴파일 에러, 한국어는 `_other`만). `t("board.empty")`는 키까지 타입 검사된다. 문구 안의 강조는 `<b>` 태그 + `<Trans components={{ b: ... }} />`.
  - **쓰는 법: `import { t } from "@/shared/i18n"`만** — 훅(useTranslation) 없이. 언어가 바뀌면 `LanguageRoot`(main.tsx)가 앱 전체를 key로 다시 그리기 때문(입력 중 상태는 초기화, URL·쿼리 캐시·Redux는 유지). **단, 모듈 최상단 상수에 t() 결과를 담으면 언어가 바뀌어도 그대로다** — 렌더 중에 부르거나 `labelRecord`(getter, `shared/lib/enumMeta.ts`)로 둘 것. `STATUS_META[s].label`, `TYPE_META[t]` 등 기존 사용처는 getter라 그대로 동작한다.
  - **언어 결정**: 서버 `User.Locale`(마이그레이션 `AddUserLocale`, `PUT /api/me/locale`) → 이 PC localStorage(`itsm.language`) → 브라우저 언어(ko면 한국어, 그 외 영어). 처음 접속하면 정해진 언어를 서버에 저장(알림 메일 언어용, `useSyncMyLanguage`). 헤더 이름 메뉴에서 바꾸면 서버에도 저장돼 다른 PC에서도 같은 언어. `<html lang>`도 같이 바뀌어 날짜·숫자 형식(`format.ts`)이 따라간다.
  - 번역하지 않는 것: 사람이 입력한 내용(티켓 제목·댓글), 사람 이름·부서, mock 데이터.
  - 모든 API 요청에 `Accept-Language: ko|en`을 붙인다(`client.ts`) — 서버가 이 언어로 오류 메시지를 만든다(2단계).
  - 게시판 그룹 머리글은 서버 key(상태 값, `unassigned`, `all`)를 화면에서 번역한다(`board/labels.ts` `groupLabel`). 담당자·시스템·카테고리 그룹은 서버의 이름 그대로.
  - **2단계: 서버 문구** (2026-12-16 완료): `Program.cs`의 `UseRequestLocalization`이 `Accept-Language`만 보고 요청 언어를 정한다(없거나 모르는 언어 → 한국어, 요청 밖 백그라운드도 한국어 — `DefaultThreadCurrentUICulture`). 서버 오류 메시지(`{ message }`, 약 60개)는 전부 `Shared/Localization/Messages.cs`에 `T("한국어", "English")` 쌍으로 모았다(한쪽이 빠지면 컴파일 에러 — resx 대신 고른 이유는 `I18N_GUIDE.md`). **새 오류 메시지는 서비스에 문자열을 직접 쓰지 말고 `Messages`에 추가할 것.** 관리자 일반 설정의 이름·설명·단위는 `AppSettingDefinition`의 `LocalizedText(Ko, En)`. 로그·예외 메시지는 대상 아님. **시스템 상태 변경 사유**(2026-12-16): 자동 종료·"SLA 정지 자동 해제" 이벤트는 `TicketStatusEvent.SystemReason`(enum `Domain/SystemReason`, 문자열 저장) + `SystemReasonValue`(자동 종료 일수)를 함께 남기고, 화면(`CommentTimeline`의 `systemReasonText`)이 코드로 번역한다(locales `comments.timeline.systemReason.*`). 한국어 문장 `Reason`도 감사 기록용으로 그대로 저장. 마이그레이션 `AddStatusEventSystemReason`이 기존 이벤트의 문장을 보고 코드를 채운다. **새 시스템 사유를 만들 때는 enum 값 + 프론트 문구를 추가하고 `Reason` 대신 코드로 표시되게 할 것.**
  - **3단계: 알림 메일** (2026-12-16 완료): 메일 언어 = **받는 사람**의 `User.Locale`(티켓을 만든 사람의 언어가 아님). 없거나 모르는 값이면 한국어(한 번도 접속하지 않은 사람 — 접속하면 화면이 언어를 저장한다). 메일 고정 문구는 `TicketCreatedContent`의 `Text`(한국어·영어 쌍, `LocalizedText.For(locale)`), 역할은 `NotificationRole` enum으로 넘겨 메일에서 번역. `EnumLabels`도 `LocalizedText`(게시판 그룹 머리글은 요청 언어 `.Current`). 사람이 쓴 제목·내용·이름은 그대로. 개발용 `RedirectTo` 안내 줄은 한국어 그대로.

- **사용자 시간대 — 알림 메일 시각** (2026-12-15): 해외 법인 직원(같은 Entra 테넌트, @vatechamerica.com 등)도 쓰므로 메일 시각을 받는 사람 시간대로 쓴다.
  - `User.TimeZone`(IANA, nullable, 마이그레이션 `AddUserTimeZone`). **브라우저가 자동 저장**: `App.tsx`의 `useSyncMyTimeZone()`이 화면을 열 때 `Intl...resolvedOptions().timeZone`이 `/api/me`의 값과 다르면 `PUT /api/me/timezone`(출장 등으로 PC 시간대가 바뀌면 다음 접속 때 따라감). 사용자가 고르는 설정 화면은 없다.
  - 한 번도 접속하지 않은 사람(대리 접수된 요청자 등)·알 수 없는 값은 `Notifications:TimeZone`(기본 Asia/Seoul). 나중에 정확도가 필요하면 Graph `mailboxSettings.timeZone`(Outlook 설정 시간대, `MailboxSettings.Read` 권한)으로 채울 수 있다.
  - 공용 `Shared/TimeZones`: `Resolve(사용자, 기본)`, `OffsetLabel`(그 시각 기준 `GMT+9`/`GMT-4`/`GMT+5:30` — 서머타임 반영). IANA 이름은 Windows에서도 .NET이 ICU로 찾는다.
  - 메일 문구 언어도 받는 사람 기준(`User.Locale`) — 아래 "다국어" 3단계.

- **참조자(Observer) 추가** (2026-12-03): 담당자가 아닌 참조자를 `TicketObserver`(복합키 `TicketId+UserId`, `AddedAt`) 별도 테이블로 추가했다. 마이그레이션명은 `AddTicketObserver`. `TicketAssignee`에 Role 컬럼을 넣지 않은 이유는 담당자 필터, `AssigneeCount`, 담당자별 그룹핑, 대표 담당자 유니크 인덱스, 자동종료 행위자 대체 로직이 모두 "TicketAssignee 행 = 담당자"를 전제로 하기 때문이다. 한 사람이 같은 티켓의 담당자이면서 참조자일 수는 없다. 담당자인 사람을 참조자 목록에 넣어 저장하면 참조자에서 빠지고(담당자 우선), 참조자를 담당자로 지정하면 참조자 행은 같은 트랜잭션에서 자동 제거된다. 참조자는 상세 DTO(`Observers`)에만 노출하고 목록 DTO에는 넣지 않았다. 티켓을 만들 때 `CreateTicketRequest.Observers`(선택)로 참조자를 함께 지정할 수 있고, 티켓과 같은 `SaveChanges`에서 저장된다(같은 userId가 중복으로 오면 한 번만 추가). 이미 있는 티켓은 상세 모달에서 바꾼 뒤 "저장"한다(참조자 개별 추가/해제 API는 2026-12-14에 삭제). 칩 UI는 `features/observers/ObserverPicker.tsx`로 공용화해 새 티켓 다이얼로그와 상세 모달이 함께 쓴다. 목록 조회는 `observerId` 쿼리 파라미터로 "내가 참조 중인 티켓"을 필터링할 수 있고, 게시판의 "내 참조" 빠른 뷰 탭이 현재 사용자 id로 이걸 쓴다(2026-12-14). 저장된 뷰에도 `observerId`가 함께 저장된다. "내 요청" 탭(2026-12-29)도 같은 방식으로 `requesterId`(요청자 = 나, 등록만 한 대리 접수는 제외)를 쓴다. Teams 알림이 붙으면 참조자도 알림 대상에 포함해야 한다. **역할 구분 제거 (2026-12-04)**: 처음엔 `ObserverRole{Cc,Supervisor}` 역할 컬럼이 있었으나 CC와 감독을 나눌 필요가 없다는 사용자 판단으로 제거했다(마이그레이션 `RemoveObserverRole`, 기존 참조자 행은 유지되고 Role 컬럼만 삭제).

- **내부 메모 = 그 티켓 담당자들끼리의 대화** (2026-12-11): ITSM에는 전역 역할(상담원/관리자/요청자)이 없다 — 누구나 요청자도 담당자도 될 수 있고, 요청자·담당자·참조자는 티켓마다 정해진다. 그래서 내부 메모(`TicketComment.IsInternal`)를 볼 수 있는지는 오직 "현재 사용자가 이 티켓의 담당자인가"로 판단한다(`Features/Comments/InternalNoteAccess`). 요청자·참조자·그 외 사용자에게는 안 보인다(참조자는 요청자 쪽 사람일 수 있어서 — 내부 메모가 필요하면 담당자로 지정). 담당자에서 빠지면 그때부터 안 보이고, 새로 지정되면 이전 내부 메모까지 모두 보인다(인수인계).
  - 서버가 거른다: 상세 `Timeline`과 `GET .../comments`에서 내부 메모를 빼고, 상세 DTO의 `canViewInternalNotes`로 알려준다. `TicketService`는 `ICurrentUser`를 주입받아 판단한다(상세는 담당자·참조자·상태 변경 API의 응답으로도 쓰이므로 호출자마다 사용자를 넘기지 않음). 비담당자의 내부 메모 작성은 403(`ServiceErrorType.Forbidden`), 내부 메모에서 비담당자 멘션은 400.
  - 프론트: 담당자에게만 내부 메모 토글과 활동 내역의 "내부 대화" 탭이 보인다. 내부 메모의 멘션 후보는 이 티켓 담당자뿐.
  - Teams/멘션 알림을 붙일 때 내부 메모 알림은 담당자에게만 보낼 것.

- **현재 로그인 사용자(`ICurrentUser`) + 개발용 인증** (2026-12-07): 행위자(상태 변경자·댓글 작성자·저장된 뷰 소유자·티켓 등록자)는 요청 바디가 아니라 서버가 현재 로그인 사용자로 정한다. Entra ID 연동을 전제로 ASP.NET Core 인증 파이프라인을 그대로 쓴다.
  - `Shared/Auth/ICurrentUser`: `HttpContext.User`(ClaimsPrincipal)에서 DB `User`를 찾는다 — `oid` 클레임 → `User.EntraObjectId`, 없으면 `preferred_username`/이메일 → `User.Email`. 이메일로 찾았는데 `oid`가 있으면 `EntraObjectId`를 채워 연결한다(Entra 첫 로그인 시 기존 사용자 매칭). 인증 방식과 무관하므로 Entra 연동 시 이 클래스는 그대로 둔다.
  - `Shared/Auth/DevAuthenticationHandler`: `DevAuth:Enabled=true`일 때만 등록(`appsettings.Development.json`에만 켜져 있음). **Development 환경이 아닌데 켜져 있으면 기동을 멈춘다**(2026-12-22 — 운영에서 환경 변수 실수로 전원이 한 사용자로 로그인되는 것을 막음, 테스트 `Auth/DevAuthEnvironmentGuardTests`). 모든 요청을 `DevAuth:UserEmail`(기본 김진운) 사용자로 로그인시킨다. 다른 사람으로 테스트하려면 이 값을 시드 사용자 이메일로 바꾸고 API를 재시작. **`DevAuth:Enabled`가 켜져 있으면 Entra 설정이 있어도 개발용 인증이 우선**한다(아래 "Entra ID SSO"). 인증 방식이 아예 없는 환경에서는 현재 사용자가 필요한 API가 401이다.
  - `GET /api/me`(`Features/Me`) → 프론트 `features/me/api.ts`의 `useMeQuery()`. 헤더 오른쪽에 현재 사용자를 표시하고, "내 담당" 빠른 뷰에 쓴다.
  - **등록자(Creator) ≠ 요청자**: 티켓을 만든 사람은 요청자일 필요가 없다(상담원 대리 접수 등). 그래서 `CreateTicketRequest.RequesterId`는 바디로 받아 폼에서 직접 고르고, 등록자는 별도 컬럼 없이 최초 상태 이벤트(`FromStatus=null`)의 `ChangedById`로 남는다. 상세 모달 "상세 정보"의 "등록자"는 타임라인의 이 이벤트에서 읽어 표시한다. 담당자도 마찬가지로 직접 지정한다. (`CreatedByUserId` 바디 필드는 없앴다.)
  - 저장된 뷰는 항상 본인 것만 조회·생성·삭제한다(`GET /api/saved-views`에 `ownerUserId` 파라미터 없음). "내 담당" 빠른 뷰는 `useMeQuery()`의 id로 필터링한다. 프론트의 `CURRENT_USER_ID` 상수는 제거했다.
  - 관리자 권한은 `User.IsAdmin`으로 판단한다(아래 "관리자 페이지"). 그 외 권한 확인(예: 대리 접수는 상담원만)은 아직 없다.
  - **티켓 조회 범위 = 전 직원이 모든 티켓** (2026-12-22, 사용자 결정): 요청자 본인 티켓으로 제한하지 않는다. 게시판·상세·첨부·내보내기에 행 단위 권한 필터를 넣지 말 것. 예외는 내부 메모(담당자만).

- **Entra ID SSO — 브라우저는 서버 쿠키 로그인** (2026-12-15): 서버가 OpenID Connect(인가 코드 + PKCE, 클라이언트 암호)로 로그인하고 HttpOnly 쿠키(`itsm.auth`)를 발급한다. 브라우저(React)는 토큰을 들지 않는다(BFF 방식) — **사용자 결정**: SPA 토큰(MSAL.js)으로 통일하면 XSS 한 번에 토큰이 밖으로 유출돼 다른 곳에서 재사용되므로, 웹은 쿠키로 두고 모바일 앱·에이전트용 Bearer 입구는 필요할 때 옆에 추가한다(허용한 클라이언트 앱의 토큰만 받도록 좁힐 것). 위임(사용자 대신) 방식이면 `ICurrentUser`가 그대로 동작한다.
  - 구현: `Shared/Auth/EntraAuthentication.AddEntraCookieAuthentication`(Microsoft.Identity.Web `AddMicrosoftIdentityWebApp`). `/api/**` 요청은 로그인 페이지로 302하지 않고 401(권한 없음은 403)만 준다 — 단 `/api/auth/login`은 Entra로 보낸다. 쿠키: SameSite=Lax(CSRF 대부분 차단), 8시간 슬라이딩.
  - **인증 방식 선택(Program.cs)**: `DevAuth:Enabled=true` → 개발용 인증 / 아니고 `AzureAd:ClientId`가 있으면 → Entra / 둘 다 없으면 인증 없음. 인증 방식이 있으면 **전역 FallbackPolicy = 로그인 필수**(API 전부. 예외는 `[AllowAnonymous]`인 `Features/Auth/AuthController`). 정적 파일(`UseStaticFiles`)·`/` 기본 문서·SPA 폴백(`MapFallbackToFile(...).AllowAnonymous()`, 2026-12-21)은 로그인 없이 내려가고(index.html엔 데이터가 없음), 화면이 `/api/me` 401을 받아 로그인으로 보낸다.
  - 로그인/로그아웃: `GET /api/auth/login?returnUrl=`(이 사이트 안 경로만 허용 — open redirect 방지), `POST /api/auth/logout`(쿠키 + Entra 로그아웃, 헤더 이름 메뉴 → 끝나면 `/signed-out`). 프론트 `shared/api/client.ts`가 401이면 로그인으로 이동(30초 안 두 번째 401은 이동하지 않고 에러 — 무한 왕복 방지).
  - **첫 로그인 자동 등록(JIT)**: `CurrentUser`가 oid·이메일로 못 찾으면 토큰의 `name`·`preferred_username`으로 `User`를 만든다(부서·회사는 토큰에 없어 비어 있으면 `IUserDirectory`(Graph)로 채운다 — 2026-12-30. 예전에 빈 값으로 등록된 사람도 다음 접속 때 채워지고, 이미 있는 값은 덮어쓰지 않는다. 최대 3초만 기다리고 실패해도 로그인은 된다. 다시 묻는 간격은 성공·부서 없음 하루, 실패 10분). oid가 없는(개발용 인증) 경우는 만들지 않는다. 동시 첫 요청은 유니크 인덱스 위반 시 다시 조회.
  - 설정: `appsettings.json`의 `AzureAd`(Instance/TenantId/ClientId/CallbackPath `/signin-oidc`/SignedOutCallbackPath `/signout-callback-oidc`). **클라이언트 암호는 저장소에 넣지 않는다** — 개발 `dotnet user-secrets set "AzureAd:ClientSecret" ...`, 운영 환경 변수 `AzureAd__ClientSecret`. 앱 등록(웹 플랫폼) 리디렉션 URI: `http://localhost:5173/signin-oidc`, `http://localhost:5173/signout-callback-oidc`(+ 운영 주소의 같은 경로, https).
  - dev: vite 프록시가 `/api`, `/signin-oidc`, `/signout-callback-oidc`를 5012로 넘기며 **`changeOrigin: false`**(Host를 5173 그대로 — API가 redirect_uri를 요청 Host로 만들기 때문). Entra로 테스트하려면 `appsettings.Development.json`의 `DevAuth:Enabled`를 false로.
  - 운영 주의: 리버스 프록시(nginx 등) 뒤에 두면 `UseForwardedHeaders`가 있어야 redirect_uri가 https로 만들어진다(IIS in-process면 불필요). 서버가 여러 대면 Data Protection 키 공유 필요(쿠키 복호화).
  - **남은 일**: (1) 실제 앱 등록 후 로그인 왕복 확인(TenantId/ClientId 설정, dev는 `DevAuth:Enabled=false`). (2) 로그아웃 후 화면은 2026-12-21에 구현했고, 실제 Entra 왕복으로는 아직 확인하지 않았다.
  - **로그아웃 후 화면 `/signed-out`** (2026-12-21): 예전엔 로그아웃 → `/` → `/api/me` 401 → 곧바로 다시 Microsoft 로그인 화면이었다. 이제 `AuthController.Logout`의 RedirectUri가 `/signed-out`이고, 그 화면(`features/auth/SignedOutPage.tsx`)은 API를 부르지 않고 "로그아웃되었습니다 [다시 로그인]"만 보여 준다(언어는 이 PC 저장값). 로그인 사용자 전용 동기화(`useSyncMyTimeZone`/`useSyncMyLanguage` → `/api/me`)는 `App.tsx`의 `SignedInApp` 안으로 옮겨 이 화면에선 돌지 않는다. **로그인 없이 볼 화면을 더 만들면 `SignedInApp` 밖 라우트에 둘 것.** 개발용 인증은 로그아웃이 없으므로 그대로 `/`로 간다.
  - 패키지: Microsoft.Identity.Web 4.19.0. 이것이 끌고 오는 `Microsoft.Bcl.Cryptography` 10.0.2 취약점(GHSA-jhxf-6qff-p2jg) 때문에 10.0.16 직접 참조로 고정. 테스트 `tests/Itsm.Api.Tests/Auth/CurrentUserTests.cs`.

- **사람 아바타 = Microsoft 365 프로필 사진** (2026-12-21): 아바타(헤더의 나, 게시판 대표 담당자, 담당자·참조자 칩)는 공용 `shared/components/UserAvatar.tsx`로 그린다. `<img src="/api/users/{id}/photo">`를 먼저 시도하고, 사진이 없거나(404) 불러오지 못하면 예전처럼 색 동그라미 + 이름 첫 글자(Radix Avatar의 Fallback). 새로 아바타를 그릴 때도 이 컴포넌트를 쓸 것.
  - 백엔드 `Features/Users`: `GraphUserPhotoSource`가 **앱 자신의 권한(클라이언트 자격 증명, MSAL — Microsoft.Identity.Web에 딸려 옴)**으로 Graph `users/{oid 또는 이메일}/photos/96x96/$value`(없으면 `photo/$value`)를 부른다. 로그인한 사람의 위임 토큰을 쓰지 않은 이유: 한 번도 로그인하지 않은 요청자 사진도 보여야 하고, 위임 토큰을 쓰려면 서버에 토큰 캐시를 두어야 하며, 개발용 인증(DevAuth)에선 토큰이 없어서. 필요: `AzureAd:TenantId/ClientId/ClientSecret`(로그인과 같은 앱 등록) + Graph **애플리케이션** 권한 `ProfilePhoto.Read.All`(또는 `User.Read.All`) + 관리자 동의 — 하나라도 없으면 Graph를 부르지 않고 404(첫 글자). 그래서 ClientSecret이 있으면 **DevAuth로 띄워도 사진이 나온다**.
  - 사람 찾기: `User.EntraObjectId`가 있으면 그걸로, 없으면 `User.Email`(UPN과 다르면 못 찾음 → 첫 글자).
  - 기억: `UserPhotoService`가 `IMemoryCache`에 사용자별로 사진 6시간, 사진 없음 1시간, 오류(권한 없음 403 등) 5분. 브라우저는 `Cache-Control: private` 사진 `max-age=3600`, 404 `max-age=300` → **사진을 바꾸면 최대 약 7시간, 처음 올리거나 이메일이 바뀌면 최대 약 1시간 뒤 반영**. 서버 재시작 시 비워짐. (처음엔 사진 없음도 6시간·1시간이었으나, 이메일을 고친 뒤에도 서버가 예전 "사진 없음"을 기억해 반영이 안 되는 일을 겪고 2026-12-21에 줄임 — 다시 묻는 비용은 이 규모에서 무시할 만함)
  - 테스트 `tests/Itsm.Api.Tests/Users/UserPhotoServiceTests.cs`(가짜 사진 출처). API 테스트 호스트(`TicketVersionApiTests`, `ServerMessageLanguageTests`)는 `DevAuth:Enabled=true`를 직접 지정한다 — 개발 PC에서 Entra를 시험하느라 `appsettings.Development.json`의 DevAuth를 꺼도 깨지지 않게.

- **관리자 페이지 + 관리자 권한** (2026-12-14): `/admin`(프론트 `features/admin/AdminPage.tsx`, 탭: SLA 정책 / 시스템·카테고리 / 일반 설정 / 관리자 / 변경 이력), 백엔드 `Features/Admin`. 마이그레이션 `AddAdminSettings`.
  - **관리자 판단 = `User.IsAdmin`(bool 컬럼)**. 2026-12-11 논의에서는 "설정 파일의 관리자 이메일 목록" 정도로 생각했지만, 화면에서 관리자를 지정/해제하려고 DB 컬럼으로 정했다(사용자 결정). 전역 역할 체계(`User.Role`)는 여전히 없다 — 관리자 여부 하나만 있다. Entra App Role(예: `ITSM.Admin`)도 인정하려면 `AdminOnlyAttribute`에서 클레임을 함께 확인하면 된다.
  - **권한 확인**: `Features/Admin/AdminOnlyAttribute`(액션 필터)가 비로그인 401, 비관리자 403(`{ message }`)을 낸다. `[Authorize(Policy)]`를 쓰지 않은 이유는 개발용 인증이 꺼진 환경에 기본 인증 스킴이 없어 Challenge가 예외를 던지고, 다른 API들의 `{ message }` 응답 형식과 맞추려고. `GET /api/me`의 `isAdmin`은 헤더 프로필 메뉴의 "관리자" 항목 표시용일 뿐이다.
  - **첫 관리자**: 기동 시 `AdminBootstrap`이 **관리자가 한 명도 없을 때만** `Admin:BootstrapEmails`의 사용자를 관리자로 만든다(모든 환경). 관리자가 있으면 아무것도 안 하므로 화면에서 해제한 사람이 재시작으로 되살아나지 않는다. `appsettings.Development.json`에는 김진운, base `appsettings.json`은 빈 배열 — **운영 배포 시 첫 관리자 이메일을 넣을 것**(그 사용자가 `Users`에 이미 있어야 함. JIT 사용자 생성은 아직 없음).
  - **마지막 관리자는 해제 불가**(409) — 0명이 되면 아무도 관리자 페이지에 못 들어온다. 동시에 서로를 해제하는 경합은 막지 않았다(이 규모에선 무시).
  - **SLA 정책**: 기존 `SlaPolicy` 테이블을 그대로 편집한다(2026-12-21부터 카테고리당 1행 — 아래 "우선순위 제거"). 범위 검사: 해결 목표 1~8760시간, 자동 종료 1~365일. 낙관적 동시성은 걸지 않았다(나중 저장이 이김, 변경 이력에 둘 다 남음). 저장하면 프론트가 티켓 쿼리를 무효화해 SLA 초과 표시가 바로 바뀐다.
  - **일반 설정 저장소**: `AppSetting`(Key PK, Value 문자열, UpdatedAt/UpdatedById). 어떤 키가 있는지·기본값·허용 범위는 코드의 `Features/Admin/AppSettingDefinitions.All`이 정하고, 테이블엔 관리자가 바꾼 값만 들어간다(행 없으면 기본값, 범위를 벗어난 저장값도 기본값으로 읽음). 읽기는 `IAppSettings.GetIntAsync(key)`. 지금 정의는 `AutoClose.IntervalMinutes`(자동 종료 배치 주기, 기본 60분, 5~1440) 하나 — 배치가 매 주기 다시 읽으므로 "현재 대기가 끝난 다음 주기부터" 적용된다. **새 설정 추가 = 정의 한 줄 + 쓰는 곳에서 `GetIntAsync`**, 마이그레이션·프론트 수정 불필요(화면은 서버가 준 목록을 그대로 그림). 지금은 정수만 지원.
  - **변경 이력**: `SettingChangeLog` — 값 하나가 바뀔 때마다 한 행(Category `SlaPolicy`/`AppSetting`/`UserAdmin`, Target, Field, Old/New, 변경자, 시각). 변경과 같은 `SaveChanges`로 저장, 값이 그대로면 남기지 않는다. 서버는 원시 값(`"Hardware/Urgent"`, `"true"`)을 저장하고 한글 표시는 프론트(`ChangeLogPanel`)가 한다.
  - 테스트: `tests/Itsm.Api.Tests/Admin/AdminServiceTests.cs`.

- **티켓 유형 → 시스템 + 카테고리** (2026-12-21): 유형 enum(`TicketType`: Hardware/Account/Software/Network)을 없애고, 관리자가 목록을 관리하는 **시스템**(`TicketSystem`: VTS/VKS, 전결/웹전표/비관시, MANSA, VCSM/VCRM/VSRM, RCSM/RYSC/WCSM, PLM, MES, SAP, 기타)과 **카테고리**(`TicketCategory`: Data/Query, Bug/Error, Additional Function Dev, Update, Upgrade, System Admin Req, Interface Error)로 바꿨다. 티켓은 `SystemId`·`CategoryId`(둘 다 필수 FK, 삭제 제한). 마이그레이션 `AddTicketSystemCategory`.
  - **사용자 결정**: 카테고리는 **모든 시스템 공통** 목록(시스템별 카테고리 아님). **SLA 정책은 카테고리별**(`SlaPolicy.CategoryId`, 시스템과 무관 — 처음엔 카테고리 × 우선순위였으나 같은 날 우선순위를 없앰). 카테고리를 추가하면 SLA 1행이 기본값(`SlaPolicy.Default`)으로 같은 SaveChanges에 생긴다.
  - **삭제 없음 → `IsActive`(사용 안 함)**: 티켓이 참조하므로 지우지 않는다. 사용 안 함 항목은 새 티켓·변경 때 고를 수 없고(서버 400), 기존 티켓·필터·SLA 정책 표에는 그대로 보인다. 지금 값 그대로 저장하는 건 허용(사용 안 함이 된 값이어도). 마지막 사용 중 항목은 사용 안 함 불가(409), 이름 중복(대소문자 무시) 409.
  - 이름은 **번역하지 않는다**(시스템명은 고유명사, 카테고리는 영어 그대로) — 메일·게시판 그룹 머리글·화면 모두 입력한 이름 그대로. `SortOrder`가 선택 목록·게시판 그룹 순서.
  - 백엔드 `Features/Classification`: `GET /api/classifications`(누구나), `POST/PUT /api/admin/classifications/{systems|categories}[/{id}]`, `PUT .../order`(전체 id 목록, 빠짐·중복이면 400) — 관리자만(`[AdminOnly]`를 액션에). 변경은 `SettingChangeLog`(Category `TicketSystem`/`TicketCategory`, Field `Created`/`Name`/`IsActive`/`SortOrder`, 순서 변경 Target `*`)에 남는다. SLA 변경 이력 Target은 `"{카테고리명}/{우선순위}"`(카테고리명에 `/`가 있어 화면은 마지막 `/`로 나눔), 이전 기록은 `"Hardware/Urgent"` 그대로.
  - 게시판: 필터 `systemId=1,2`·`categoryId=3`(id 목록), Group by `system`/`category`(key = id, label = 이름). 예전 `type` 파라미터·`groupBy=type`은 없어졌고, 예전 저장된 뷰 JSON의 `type`은 `applySavedView`가 버린다.
  - 프론트 `features/classification`(`useClassificationsQuery` 5분 캐시, `ClassificationSelect`), 관리자 탭 "시스템·카테고리"(`features/admin/ClassificationPanel.tsx`), 상세 모달 "상세 정보"에서 시스템·카테고리 변경(`useTicketEdits` → "저장").
  - **기존 데이터 이전**(마이그레이션): 기본 목록을 SQL로 넣고(운영 DB에도 필요해 시드가 아님), 기존 티켓은 시스템 = 기타, 카테고리 = Account → System Admin Req / 그 외 → Bug/Error. SLA는 카테고리마다 우선순위별로 기존 정책의 첫 행 값을 이어받았다(이후 `RemovePriority`가 보통 행만 남김). Down도 구현(카테고리 → 유형 근사). 시드(`SeedData`)는 이름으로 찾아 쓴다.
  - 테스트 `tests/Itsm.Api.Tests/Classification/ClassificationServiceTests.cs`, `BoardGroupingTests`(시스템 그룹 순서).

- **우선순위 제거 — SLA는 카테고리별 해결 시간만** (2026-12-21, 사용자 결정): 누구나 긴급으로 고를 수 있고 고르는 데 제한을 둘 계획도 없어 우선순위(보통/긴급)가 의미 없다고 판단했다. `Ticket.Priority`·`SlaPolicy.Priority`·`TicketPriority` enum을 없애고, 아무 판정에도 쓰이지 않던 `SlaPolicy.FirstResponseHours`도 함께 없앴다(사용자 결정). 마이그레이션 `RemovePriority`.
  - **SLA = 카테고리당 1행**(`IX_SlaPolicies_CategoryId` 유니크): 해결 목표 시간 + 자동 종료 일수. 조회 테이블은 `Dictionary<int CategoryId, SlaPolicy>`(`SlaCalculator.GetPolicyLookupAsync`). 새 카테고리 기본값 `SlaPolicy.Default()` = 72시간·3일.
  - **데이터 이전**: 카테고리마다 **보통(Normal) 행의 값**을 이어받고 긴급 행은 지운다(사용자 결정 — 긴급 값 2h/24h를 쓰면 SLA 초과가 훨씬 잦아짐). Down은 우선순위를 전부 보통으로, 긴급 행을 기본값(2h/24h/3일)으로 다시 만든다. 임시 DB에서 Up → Down → Up 확인.
  - **예전 요청 호환**: 서버는 모르는 JSON 필드·쿼리 파라미터를 무시하므로 예전 화면이 `priority`를 보내도 오류가 없다. `groupBy=priority`/`sortBy=priority`는 그룹 없음/기본 정렬(`BoardGrouping.IsGrouped`에서 뺌 — 남겨 두면 Build가 예외로 500). 예전 저장된 뷰 JSON의 `priority`는 `applySavedView`가 버린다.
  - **변경 이력**: SLA 변경 Target은 이제 카테고리 이름 그대로. 예전 기록(`"Bug/Error/Urgent"`, 필드 `FirstResponseHours`)은 화면(`ChangeLogPanel`)이 끝이 `/Normal`·`/Urgent`일 때만 나눠 "Bug/Error · 긴급"으로 보여 준다(카테고리 이름에도 `/`가 있어서). 문구는 locales `admin.logs.legacyPriority`.
  - 메일 제목의 `[긴급]`, 본문 우선순위 줄, 게시판 우선순위 컬럼·필터·정렬·그룹, 새 티켓·상세의 우선순위, `PriorityDot`을 없앴다. **색 토큰 `priority-*`는 남겼다** — `priority-normal`이 로고·링크·대표 별 등 info 강조색으로 쓰이고 있어서(`docs/design-tokens.md` 5절 예외 메모).

- **장애 대응: 파일 로그·상태 확인·DB 재시도·화면 오류 처리** (2026-12-30): DB 백업은 운영 시작 후 정하기로 함(아래 "앞으로 필요한 것").
  - **DB 순간 끊김 재시도** `Data/DbRetry`: 조회와 SaveChanges 한 번은 EF가 자동 재시도(최대 3번). **`BeginTransactionAsync`를 직접 부르면 예외가 난다 — 트랜잭션이 필요하면 `DbRetry.InTransactionAsync`를 쓸 것**(티켓 생성·상세 저장·담당자 추가가 씀). 안의 코드는 여러 번 실행될 수 있으므로 엔티티를 안에서 새로 읽거나 만들고 메일 발송 등은 밖에서 한다. 커밋 도중 끊기면 이미 저장됐는지 확인해 티켓이 두 번 생기지 않게 한다. 트랜잭션을 직접 쓰지 않는 저장(댓글 등)은 이 확인이 없어 아주 드물게 두 번 저장될 수 있다(허용).
  - **파일 로그** `Shared/Diagnostics/FileLog`(Serilog 파일 싱크만, 콘솔·`Logging:LogLevel`은 그대로): `FileLog:Directory`(기본 앱 폴더의 `logs`), `RetainedDays`(30). 운영에서는 `FileLog__Directory`를 앱 폴더 밖으로. **`AddSerilog()`로 바꾸지 말 것** — 파일만 Trace까지 받게 돼 요청 내용(댓글·본문)이 기록된다. 티켓 본문·댓글·비밀번호를 로그에 쓰지 말 것.
  - **예상 못 한 예외** `UnexpectedErrorHandler` → 500 `{ message, errorId }`, 같은 번호로 로그. 사용자가 떠나 취소된 요청은 남기지 않는다.
  - **상태 확인**: `GET /health/live`(프로세스), `GET /health/ready`(DB, 안 되면 503). 로그인 불필요, 본문은 한 단어. 이 주소를 주기적으로 확인하고 알리는 감시 도구는 아직 없다.
  - **화면 오류** `shared/components/ErrorBoundary`: 앱 전체(`main.tsx` → `AppErrorPage`)와 상세 모달(`TicketDetailErrorBoundary` — 게시판은 남음). `shared/lib/errorReport.ts`가 `POST /api/client-errors`로 보내 서버 로그에 남긴다(화면에 보인 번호와 같음, DB 저장 없음).
  - 테스트 `tests/Itsm.Api.Tests/Reliability`(실제로 DB 세션을 끊어 확인). 테스트에서는 파일 로그를 끈다(`DisableFileLog`).

- **요청자 회사(법인) 표시** (2026-12-30, 사용자 요청): `User.Company`(마이그레이션 `AddUserCompany`, 모르면 빈 문자열) = 디렉터리의 `companyName` 그대로. 상세 모달 "상세 정보"(`requesterCompany`)와 Excel/CSV에 "소속"이라는 이름으로만 쓴다. 부서와 같은 두 경로(첫 로그인 `CurrentUser`, 사람 고르기 `EnsureFromDirectoryAsync`)로 채운다. 티켓이 아니라 사람에 붙은 값이라 회사가 바뀌면 예전 티켓도 새 회사로 보인다. 이메일 도메인으로 법인을 추정하지 말 것(vatechglobal.com을 여러 법인이 함께 씀). 디렉터리에 회사명이 없는 계정이 약 18%이고 같은 법인의 표기가 갈린 것도 있다 — 법인별 필터·집계를 만들면 정리가 필요.

- **기능별 폴더 재구성** (2026-12-04): 프로세스 이해를 쉽게 하려고 백엔드(레이어별 `Controllers/Services/Contracts`)와 프론트(`api/`, `components/domain/`, `ticket-detail/`)를 기능별 폴더로 바꿨다. 백엔드 `Features/<기능>`과 프론트 `features/<기능>`이 1:1로 같은 이름이다(대응표는 `PROJECT_SUMMARY.md` 12장). 동작·API URL·DB 스키마는 바뀌지 않았다.
  - 백엔드: 862줄 `TicketService`를 Board/Tickets/StatusWorkflow/Sla/Assignees/Observers/Comments 서비스로 분할했다. 컨트롤러는 모두 `Shared/ApiControllerBase`를 상속하고 기존 라우트를 그대로 쓴다. 변경 후 상세를 돌려줘야 하는 서비스는 `ITicketService.GetTicketDetailAsync`를 주입받는다. 엔티티→DTO 변환은 각 DTO의 `From()`과 `Tickets/TicketDetailMapper`. `Domain/`, `Data/`는 공유라 그대로.
  - 프론트: 각 기능 폴더에 `api.ts`(API 함수 + 훅)와 `types.ts`를 둔다. 여러 기능이 서로의 캐시를 건드리므로 캐시 키(`shared/api/queryKeys.ts`)와 티켓 변경 mutation의 공통 onSuccess(`shared/api/ticketCache.ts`의 `applyTicketChange`)는 shared에 둔다.
  - **Redux `uiSlice` 제거**: 상세 모달이 열린 티켓(`selectedTicketId`)은 이미 URL(`/tickets/:id`)과 동기화돼 있었으므로 Redux 사본을 없애고 `TicketDetailDialog`가 `useParams`로 직접 읽는다. 상세를 열려면 `navigate(`/tickets/${id}`)`, 닫으면 `/`. 이 과정에서 "새 티켓 생성 후 상세 자동 열기"가 URL을 바꾸지 않던 문제도 같이 정리됐다(이제 `/tickets/{새id}`로 이동). Redux 슬라이스는 `boardSlice` 하나만 남았다.
  - 계획(PROJECT_SUMMARY 12장 초안)과 다르게 한 것: `lib/utils.ts`는 shadcn 전용 파일이라 `components/ui`와 같은 이유로 위치 유지. `AppHeader`는 새 티켓 다이얼로그·내보내기를 import하고 게시판에서만 쓰여서 `shared`가 아니라 `features/board`에 둠. `statusMeta.ts`는 공용 라벨(`shared/lib/enumMeta.ts`), 전이 규칙(`features/status-workflow/statusTransitions.ts`), Group/Sort 라벨(`features/board/labels.ts`)로 나눔.

## API 라우트 (Phase 3 구현 완료)

```
GET    /api/tickets              (종료 티켓은 7일 이내만, includeAllClosed=true 또는 search가 있으면 전부) 필터/정렬 + (groupBy=none) page/pageSize 페이징 | (그룹) 그룹별 앞 groupSize건 + groupLimits로 펼친 그룹. 응답 groups(count=그룹 전체 건수) + totalCount
GET    /api/tickets/{id}         댓글+상태이력 병합 타임라인 포함
POST   /api/tickets              요청자·담당자(Assignees)·참조자(Observers)·첨부 링크(Attachments) 지정, 등록자 = 현재 로그인 사용자
PATCH  /api/tickets/{id}           상세 모달 "저장": 일반 필드·상태·핑퐁 사유·담당자·참조자(전체 목록)를 한 트랜잭션으로. If-Match 선택 — 다르면 409 VersionConflict
PATCH  /api/tickets/{id}/status    상태 전이 + PingPongReason 변경 (게시판 일괄 상태 변경이 씀), If-Match 동일
POST   /api/tickets/{id}/assignees      담당자 한 명 추가 (게시판 일괄 지정 전용 — 상세 모달은 PATCH /api/tickets/{id}로 저장)
# 담당자 해제·참조자 추가/해제 개별 API는 2026-12-14에 삭제 — 상세 모달 "저장"(PATCH /api/tickets/{id})이 대신한다

POST   /api/tickets/{id}/attachments                          첨부 링크 추가 { url, name? } → 상세 DTO
DELETE /api/tickets/{id}/attachments/{attachmentId}           추가한 사람·담당자·관리자만 (아니면 403)

GET    /api/tickets/{id}/comments
POST   /api/tickets/{id}/comments

GET    /api/tickets/export?format=xlsx|csv&(GET /api/tickets와 같은 필터·검색·정렬)   조건에 맞는 전부를 파일로 (페이지·그룹 없음)
       ...&ids=1,2,3                                                                   선택한 티켓만 (필터 무시, 정렬만 따름)
# Power BI 엔드포인트(/export/powerbi)는 2026-12-22에 삭제 — 직접 연동은 하지 않는다

GET    /api/classifications      시스템·카테고리 목록(사용 안 함 포함, 표시 순서대로) — 로그인 사용자 누구나

GET    /api/me                   현재 로그인 사용자 (개발 환경은 DevAuth:UserEmail 사용자)
GET    /api/users/{id}/photo     프로필 사진(Graph, 96x96) — 없으면 404 → 화면은 이름 첫 글자
GET    /api/users/search?q=      사람 이름 검색(회사 디렉터리, 없으면 DB) — 이미 ITSM 사용자면 userId 포함
POST   /api/users/directory/{oid}  고른 디렉터리 사용자를 ITSM 사용자로(없으면 생성, 이름·부서 갱신) → { id, name, email, department }
PUT    /api/me/timezone          { timeZone } 브라우저 시간대 저장 (IANA, 모르는 값은 400)
PUT    /api/me/locale            { locale } 화면·알림 언어 저장 ("ko"|"en", 그 외 400)
GET    /api/auth/login?returnUrl=  Entra 로그인 시작 (익명 허용, 로그인 후 returnUrl로)
POST   /api/auth/logout            쿠키 + Entra 로그아웃 (익명 허용)
# 인증 방식이 설정돼 있으면 위 두 개를 뺀 모든 API·화면이 로그인 필수 (미로그인 API는 401)

POST   /api/client-errors        화면 오류를 서버 로그에 남김 { errorId, message, stack, componentStack, path } → 204
GET    /health/live, /health/ready   상태 확인(로그인 불필요)

GET    /api/saved-views              내 저장된 뷰 (소유자 = 현재 로그인 사용자)
POST   /api/saved-views
DELETE /api/saved-views/{id}         내 뷰 삭제 (204). 없거나 남의 뷰면 404

# 관리자 전용 ([AdminOnly] — 비로그인 401, 비관리자 403). 아래 "관리자 페이지" 결정 기록 참고
GET    /api/admin/sla-policies
PUT    /api/admin/sla-policies/{id}          { resolutionHours, autoCloseDaysAfterResolved } — 카테고리당 1행
GET    /api/admin/holidays?year=2027         기본 공휴일(id null) + 추가 휴일
POST   /api/admin/holidays                   { date, name } — 이미 휴일이면 409, 주말이면 400
DELETE /api/admin/holidays/{id}              추가 휴일만
GET    /api/admin/settings                   정의(AppSettingDefinitions) + 현재 값
PUT    /api/admin/settings/{key}             { value }
GET    /api/admin/users
PUT    /api/admin/users/{userId}/admin       { isAdmin } — 마지막 관리자 해제는 409
GET    /api/admin/change-logs?take=200       최신순
POST   /api/admin/classifications/{systems|categories}            { name } 추가 (카테고리는 SLA 2행도 생성)
PUT    /api/admin/classifications/{systems|categories}/{id}       { name, isActive } 이름 변경·사용 안 함
PUT    /api/admin/classifications/{systems|categories}/order      { ids } 전체 목록 순서
```

## 지금은 하지 않는 것 (범위 제외, TODO 주석만)

- 모바일 앱·에이전트용 Bearer 토큰 입구 (브라우저 쿠키 SSO는 2026-12-15 구현 — 위 "Entra ID SSO". 붙일 때: 앱 등록의 API 노출 `access_as_user` + `AddMicrosoftIdentityWebApi` + Authorization 헤더 유무로 스킴을 고르는 정책 스킴)
- SignalR 실시간 업데이트 (`Hubs/` 폴더만 존재, 구현은 비워둠). **2026-12-14 보류 결정(사용자)**: 부하 문제가 아니라 아직 필요가 없어서 — 게시판 30초 폴링 + 저장 시 동시 수정 감지로 충분하다고 봄. 다시 검토할 때: 상담원이 "새 티켓이 늦게 보인다/같은 티켓을 동시에 잡는다"고 할 때, 화면 내 알림(벨)이 필요할 때. 그 전에 폴링 간격 단축·상세 모달 주기 재조회 같은 싼 방법을 먼저 고려.
- **중복 티켓 지정("이 티켓은 저 티켓과 같은 건")** (2026-12-28, 사용자 결정): 화면에 지정 버튼이 없는데 `PATCH /api/tickets/{id}`만 `duplicateOfTicketId`를 받고 있어서(서로 중복 지정·해제 불가 버그) 요청에서 뺐다. `Ticket.DuplicateOfTicketId` 컬럼과 상세의 "연관 티켓" 링크(값이 있을 때만 보임)는 남아 있다. 다시 만들 때는 순환 지정 거부 + 해제 + 지정 화면을 함께 넣을 것.
- **Teams 알림 — 하지 않는다** (2026-12-22, 사용자 결정): 알림은 메일로 충분. 활동 피드(벨) 알림을 검토했으나 ITSM Teams 앱(매니페스트 zip)을 관리 센터에 올리고 Graph 앱 권한을 받아야 해서 접었다. 다시 하게 되면 활동 피드 방식이 가장 가볍다(봇·Azure 리소스 불필요, `GraphAppClient` 재사용, 받는 사람은 `TicketNotificationService.Recipients` 재사용). 채널 알림·일정(캘린더) 연동도 하지 않는다.
- **Power BI 직접 연동 — 하지 않는다** (2026-12-22, 사용자 결정): 내보낸 Excel/CSV를 Power BI로 가져와 쓴다. 스텁 엔드포인트와 화면 메뉴는 삭제했다. 다시 하게 되면(자동 새로 고침이 필요해지면) 선택지는 (1) 보고용 SQL 뷰 + 읽기 전용 DB 계정으로 Power BI가 DB에 직접 연결(게이트웨이 필요), (2) API 피드 — 브라우저 쿠키는 Power BI에서 못 쓰므로 Entra Bearer 입구(아래 첫 항목)가 먼저 있어야 함. (지난 기록 — 2026-12-14 Teams 검토 때 정리한 필요 권한 메모: 로그인 `User.Read`(위임), 메일 `Mail.Send`(애플리케이션 — 발신 전용 공유 사서함 하나로 제한 정책 필수) 또는 사내 SMTP 릴레이, Teams 활동 피드 알림 `TeamsActivity.Send`(애플리케이션) + 받는 사람에게 ITSM Teams 앱 설치(관리자 정책 배포 또는 `TeamsAppInstallation.ReadWriteSelfForUser.All`), 로그인한 적 없는 사람의 Entra ID를 이메일로 찾으려면 `User.Read.All`(애플리케이션).)
- 파일 업로드·저장(Azure Blob 포함) — 첨부는 링크만 받는다(2026-12-23, 사용자 결정)
- SSR, 별도 Node.js 런타임/서버 — 이 프로젝트는 처음부터 끝까지 "Vite 정적 빌드 + 단일 Kestrel 서버" 구조로 간다

## 앞으로 필요한 것 (메모, 미구현)

- **DB 백업** (2026-12-30, 사용자 결정: 운영 시작 후 정함): 정할 것은 잃어도 되는 데이터 범위(하루치면 매일 전체 백업, 더 짧으면 로그 백업 추가), 보관 기간, DB 서버가 아닌 곳에 사본 두기, 복원 연습. SQL Server Express면 예약 실행(Agent)이 없어 Windows 작업 스케줄러를 쓴다.
- **SLA 정책 소급 적용 여부 재검토**: 지금은 정책을 바꾸면 진행 중·해결됨 티켓에도 바로 적용된다(`AutoCloseBackgroundService`와 `IsOverdue` 계산이 매번 정책 테이블을 새로 읽음 — 관리자 페이지 안내 문구에도 그렇게 적혀 있음). 해결 시점 규칙을 고정하려면 `Resolved` 전이 시점에 자동종료 예정 시각을 티켓에 저장하는 방식으로 바꿔야 한다.
