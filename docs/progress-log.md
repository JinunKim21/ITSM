# 진행 로그

`docs/scaffold-request.md` 섹션 0의 규칙에 따라, 페이즈가 끝날 때마다 이 파일에 요약을 추가한다. 아래는 이 파일을 처음 만들면서 지금까지(Phase 1~3) 진행된 내용을 소급 정리한 것.

---

## 2026-08-31 — Phase 1~3 소급 정리 (progress-log.md 신설)

### Phase 1 — 뼈대 준비 (완료)

- `.claude/agents/`에 서브에이전트 4개 정의: `backend-architect`, `frontend-architect`, `build-integration`, `db-schema-reviewer`
- 솔루션 구조 생성: `itsm.slnx` + `src/Itsm.Api`(webapi) + `tests/Itsm.Api.Tests`(xUnit) + `src/Itsm.Api/ClientApp`(Vite React TS 템플릿)
- `CLAUDE.md` 초안 작성
- 네이밍: 문서 예시(`ItsmRenewal`) 대신 기존 스캐폴드를 살려 `Itsm` 네이밍 유지(`Itsm.Api`, `Itsm.Api.Tests`)로 사용자 확인 하에 결정

### Phase 2 — DB 스키마 (완료)

- `Domain/`에 엔티티 생성: `Ticket`, `TicketAssignee`, `TicketComment`, `CommentMention`, `TicketStatusEvent`, `TicketAttachment`, `SlaPolicy`, `User` + `Enums.cs`(TicketType/Priority/Status/PingPongReason)
- `AppDbContext` 구성, 초기 마이그레이션 `InitialCreate`(2026-08-13) 생성 및 적용 확인
- `Data/SeedData.cs`로 개발용 시드 데이터(사용자·티켓 예시) 작성
- DB는 SQL Server(LocalDB) 확정 — 별도 서버 설치 없이 로컬 개발 가능해서 선택. 프로덕션 연결 문자열은 미정
- 설계 원칙 반영: SLA 정지 시간은 컬럼 캐싱 대신 `TicketStatusEvent`(`IsSlaPauseEvent=true`) 이벤트에서 매번 계산하는 방식으로 설계(캐시 갱신 버그 방지, 감사 로그 겸용, 정책 변경 시 소급 재계산 가능 — 이 규모에서 성능 문제 없음)
- 댓글/상태로그 테이블 분리, N:M 담당자 + `IsPrimary` 유니크 필터 인덱스(`IX_TicketAssignee_OnePrimaryPerTicket`) 추가 — 대표 담당자 유일성을 DB 레벨에서 보호(문서에 없던 임의 추가)

### Phase 3 — API (완료)

- 컨트롤러: `TicketsController`, `SavedViewsController` / 서비스: `TicketService`, `SavedViewService`, `AutoCloseBackgroundService`(`IHostedService`)
- 마이그레이션 추가: `AddSavedView`(2026-08-14) — 문서에 없던 `SavedView` 엔티티를 최소 형태(`Id, Name, OwnerUserId, FiltersJson, CreatedAt`)로 신설, 필터 조합은 파싱하지 않고 JSON 문자열째 저장
- 상태 전이 규칙(`AllowedTransitions`) 구현 + `PingPongReason` 설정/해제 시 SLA 정지 이벤트 기록
- 임의 결정 다수 (자세한 이유는 `CLAUDE.md`의 "결정 기록" 참고):
  - `PATCH /api/tickets/{id}/status` 하나로 "상태 전이"와 "핑퐁 사유만 변경"을 모두 처리 (`UpdatePingPongReason` 플래그로 두 의도 구분)
  - `Reopened` 전이 시 `ResolvedAt`/`ClosedAt` 리셋, `InProgress`를 벗어나는데 `PingPongReason`이 남아있으면 서버가 자동 해제
  - 인증이 없어 `ActorUserId`/`AuthorId`/`CreatedByUserId`/`OwnerUserId`를 요청 바디로 직접 받음 (Entra ID 연동 시 `ClaimsPrincipal`로 교체 예정, TODO 주석 표시됨)
  - 대표 담당자 삭제 시 남은 담당자 중 `AssignedAt`이 가장 이른 사람으로 자동 승격
  - `IsOverdue` 계산식: `(기준시각 - CreatedAt) - CalculatePausedDuration`, 상태별로 기준 시각 다르게 적용
  - 목록 조회: 필터→정렬→페이징까지는 SQL, `slaState=overdue` 필터/일부 정렬/그룹핑은 인메모리(페이지 단위 게시판이라 이 규모에서 문제 없음)
  - 티켓 번호(`HD-`) 채번은 최댓값+1 방식, 동시성 락 없음 (트래픽 커지면 재검토)
  - enum은 JSON 문자열로 직렬화(`JsonStringEnumConverter` 등록), 쿼리스트링 콤마 리스트는 컨트롤러에서 수동 파싱
  - 자동종료 배치의 `ChangedById`는 "대표 담당자 → 첫 담당자 → 요청자" 순으로 대체(전용 시스템 계정 없음, TODO)
- `export`(xlsx/csv), `export/powerbi`, Teams/SignalR/Blob 관련은 문서 범위 제외 그대로 스텁/미구현 상태 유지

### 현재 상태 확인 (이번에 코드 훑어보며 재확인)

- `src/Itsm.Api/ClientApp/src`는 아직 `npm create vite` 직후의 기본 템플릿 그대로 (`App.tsx`, `main.tsx`, `App.css`, `index.css`만 존재) — `features/board` 등 기능 폴더, shadcn/ui, TanStack Table/Query, Tailwind, Redux는 아직 `package.json`에도 설치 안 됨 → **Phase 4 미착수**
- `Itsm.Api.csproj`는 `ClientApp\**`를 빌드에서 제외만 해뒀고 `npm install`/`npm run build` → `wwwroot` 복사 MSBuild Target은 아직 없음
- `Program.cs`에는 `UseDefaultFiles()`/`UseStaticFiles()`/`MapFallbackToFile("index.html")` 없음 → **Phase 5 미착수**
- `vite.config.ts`는 dev 프록시(`/api` → `localhost:5012`)까지만 구성됨

### 다음에 이어갈 것

- Phase 5: `.csproj` 빌드 타겟, `Program.cs` 정적 파일 서빙, `vite.config.ts` 프록시 최종 정리, `dotnet publish` 단일 산출물 검증

---

## 2026-08-31 — Phase 4: React 프론트엔드 (완료, `frontend-architect` 에이전트 위임)

### 스택 설치/설정

- Tailwind CSS v4(`@tailwindcss/vite` 플러그인, CSS-first `@theme` 설정 — v4에서는 `tailwind.config.ts` 자체가 필요 없음) + shadcn/ui(`npx shadcn add`로 `src/components/ui/`에 button/badge/dialog/sheet/dropdown-menu/select/checkbox/avatar/tabs/tooltip/input/label/textarea/sonner/separator 복사)
- React Router(`react-router-dom`), TanStack Query(`@tanstack/react-query`), TanStack Table(`@tanstack/react-table` — 설치된 버전이 v9라 `useReactTable`/`getCoreRowModel()` 기반 문서 예시와 API가 다름, `tableFeatures()` 레지스트리 방식으로 맞춰 구현), Redux Toolkit + `react-redux`
- `@/*` → `src/*` path alias (tsconfig + vite.config.ts)
- `docs/design-tokens.md`의 색상을 `src/index.css`에 HSL 변수 + `@theme inline` 매핑으로 그대로 이식. 아바타 식별용 장식 팔레트가 문서에 없어서 "아바타 전용 팔레트" 섹션을 `design-tokens.md`에 추가(도메인 상태/우선순위 토큰과는 명시적으로 분리 — 장식용이라고 표기)

### 만든 것

- `api/`: `types.ts`(백엔드 DTO와 1:1 대응하는 타입), `client.ts`(fetch 래퍼 + `ApiError`), `tickets.ts`/`savedViews.ts`(함수 + TanStack Query 훅), `mockUsers.ts`
- `app/`: Redux store — 서버 상태는 전부 TanStack Query가 갖고, Redux는 board UI 상태(필터/그룹/정렬/페이지/행선택/퀵뷰)와 "어느 티켓 드로어가 열려있는지"만 담당(`uiSlice.ts`)
- `features/board/`: `BoardPage`, `BoardToolbar`(필터/Group by/Sort 드롭다운+검색), `BoardTable`(TanStack Table v9, 서버가 내려준 그룹 경계를 접이식 헤더로 렌더링), `BulkActionBar`(일괄 상태변경/담당자/내보내기 — 전용 벌크 엔드포인트가 없어 기존 단건 API를 `Promise.allSettled`로 반복 호출), `SavedViewTabs`(퀵뷰 탭 + `/api/saved-views` GET/POST), `boardSlice`, `mockTickets.ts`(백엔드 필터/정렬/그룹 로직을 그대로 미러링한 mock 데이터셋, dev 전용)
- `features/ticket-detail/`: `TicketDetailSheet`(shadcn Sheet), `AssigneeSection`(다중 담당자 칩 + 추가/삭제), `StatusSection`(상태+핑퐁 사유 선택, `AllowedTransitions` 미러링, SLA 정지 안내, 해결 후 재오픈/종료 박스)
- `features/comments/`: `CommentTimeline`(`TicketDetailDto.timeline` 렌더링), `CommentComposer`(공개/내부 토글 + `@멘션` 자동완성)
- 게시판은 기본적으로 실제 `GET /api/tickets`(TanStack Query, 30초 폴링 — 추후 SignalR로 교체 용이하게)를 쓰고, mock 데이터는 `.env.local`의 `VITE_USE_MOCK_TICKETS=true`일 때만 켜지는 개발자 전용 스위치(기본 off)

### 임의로 정한 것들과 이유

- **TanStack Table v9 채택**: 설치 시점 최신 버전이 v9라 문서 예시(v8 API)와 다름 — `rowSelectionFeature`만 등록하고 정렬/필터/그룹핑은 TanStack 기능을 쓰지 않음(서버가 이미 필터/정렬/그룹핑을 하므로 — [[CLAUDE.md 목록 조회 페이징/그룹핑 순서]] 결정과 일관). 테이블은 컬럼 렌더링 + 행선택만 담당.
- **mock 사용자 목록 하드코딩** (`api/mockUsers.ts`): `User` 목록 조회 API 자체가 없어서(문서 범위 밖) `Data/SeedData.cs`의 이름/부서를 참고해 6명을 하드코딩. 실제 DB id와는 다를 수 있어 표시/후보 목록 용도로만 사용, 실제 배정 id로 신뢰하지 말 것.
- **저장된 뷰(SavedView) 구현**: scaffold 지시에서는 "여유 되면"이었는데 이번에 구현함 — 퀵뷰 탭(전체/내 담당/핑퐁 지연중/SLA 초과)은 클라이언트 전용, "+ 뷰 저장"은 실제 `POST /api/saved-views`로 필터 조합을 저장.
- **내보내기 버튼**: 실제 501 스텁 엔드포인트를 그대로 호출하고, 서버가 내려주는 한글 안내 메시지를 토스트로 노출(가짜 다운로드 로직 없음).
- **"새 티켓" 생성 폼 미구현**: 이번 페이즈의 필수 화면 3개(게시판/상세 드로어/벌크 액션)에 포함 안 돼서 버튼은 스텁 토스트만, `POST /api/tickets` 훅(`useCreateTicketMutation`)은 만들어뒀지만 폼 연결은 다음 페이즈로 미룸.
- **벌크 "재오픈"**: `Reopened` 전이는 `Reason`이 필수인데 벌크 UI에 사유 입력을 안 만들어서, 서버에서 티켓별로 실패하면 성공/실패를 토스트로 부분 안내하는 정도로만 처리(전용 사유입력 UI는 추후 개선 여지로 남김).
- **SLA 태그**: 계약상 `isSlaPaused`/`isOverdue` 불리언만 있고 "임박" 단계가 없어서, 완료/정지중/초과/여유 4단계로만 표시(목업도 "완료"와 "여유"에 같은 초록을 재사용하는 패턴이라 그대로 따름).

### 검증

- `npm run build`(`tsc -b && vite build`) — 통과, 에러 없음 (번들 567KB/gzip 176KB, "청크 500KB 초과" 경고만 있음 — 이번 페이즈에서 코드 스플리팅은 하지 않음). 내가 직접 재실행해서 재확인함.
- `npm run lint`(oxlint) — 통과, shadcn 자동생성 파일(`components/ui/*.tsx`)의 사전 존재 경고 3건 외 없음.
- `npm run dev` — `localhost:5173`에서 정상 기동, 커스텀 모듈 전부 컴파일 확인. 백엔드(`dotnet run`)를 같이 띄우진 않아서 실제 API 왕복까지는 검증 안 됨 — Phase 5 이후 dev 모드 통합 실행 시 확인 필요.

### 다음 페이즈 진행 전 확인 필요 (에이전트가 남긴 질문, 판단 보류)

- `.env.local`의 `VITE_USE_MOCK_TICKETS` mock 스위치를 `CLAUDE.md`에 문서화할지(현재는 `.env.example` 주석에만 있음)

### 다음에 이어갈 것

- Phase 5: `.csproj` 빌드 타겟, `Program.cs` 정적 파일 서빙, `vite.config.ts` 프록시 최종 정리, `dotnet publish` 단일 산출물 검증 — 이때 dev 모드에서 실제 백엔드와 React가 왕복하는지도 함께 확인

---

## 2026-08-31 — Phase 4 잔여 항목 마무리: 새 티켓 생성 폼 + 벌크 재오픈 사유 입력 (완료, `frontend-architect` 위임)

Phase 4에서 미룬 두 항목을 이어서 구현.

### 새 티켓 생성 폼

- `features/board/CreateTicketDialog.tsx` 신규 — shadcn `Dialog`(상세 드로어의 `Sheet`와 패턴 구분). 필드: `title`, `description`, `requesterId`(`MOCK_USERS`에서 선택), `type`, `priority`. `createdByUserId`는 입력 UI 없이 생략(서버가 `RequesterId`로 대체하는 기존 동작에 의존).
- `AppHeader.tsx`의 "새 티켓" 버튼(기존엔 스텁 토스트)을 이 다이얼로그로 교체.
- `useCreateTicketMutation()` 그대로 사용, 성공 시 방금 만든 티켓의 상세 드로어를 자동으로 여는 쪽으로 결정(둘 다 무방하다고 지시했는데, 생성 직후 확인하는 흐름이 자연스럽다고 판단).
- 실제 `POST /api/tickets` 왕복으로 `HD-1043` 생성 확인.

### 벌크 재오픈 사유 입력

- `BulkActionBar.tsx` — "상태 일괄 변경" 드롭다운에서 `Reopened` 선택 시 바로 API 호출하는 대신, `Dialog` + `Textarea`로 사유를 받는 확인 모달을 추가(드롭다운 인라인 입력보다, 벌크 작업이라 명시적 확인 단계를 두는 게 안전하다고 판단). 사유가 비어있으면 확인 버튼 비활성화.
- `handleBulkStatus`에 `reason?: string` 파라미터를 추가해서 `Reopened` 선택 시 입력된 사유를 `PATCH .../status` 요청에 포함하도록 수정. 나머지 상태는 기존처럼 사유 없이 즉시 호출.
- 실제 API로 확인: 사유 없이 `Reopened` 요청 → `400 "Reopened로 전이하려면 Reason이 필수입니다."`, 사유 포함 시 `200` + `TicketStatusEvent.Reason`에 그대로 기록됨.

### 검증

- `npm run build` — 통과(번들 574KB/gzip 177KB, 코드 스플리팅 경고는 기존과 동일 수준). 내가 직접 재실행해서 재확인함.
- `npm run lint` — 이번에 건드린 파일에는 경고 없음(기존 shadcn 소스의 사전 경고 3건은 무관).
- curl로 `POST /api/tickets`, `PATCH /api/tickets/{id}/status`(사유 없음/있음 둘 다) 실제 API 왕복 확인.

이걸로 Phase 4에서 남겨뒀던 미완성 항목 2개(새 티켓 생성 폼, 벌크 재오픈 사유 입력)는 모두 처리됨. 남은 확인 필요 항목은 `.env.local` mock 스위치 문서화 여부뿐.

### 다음에 이어갈 것

- Phase 5: `.csproj` 빌드 타겟, `Program.cs` 정적 파일 서빙, `vite.config.ts` 프록시 최종 정리, `dotnet publish` 단일 산출물 검증

---

## 2026-08-31 — Phase 5: 빌드 연동 (완료, `build-integration` 위임)

마지막 페이즈. 요청대로 이번 항목은 다른 항목보다 자세히 남긴다 — MSBuild/`Program.cs`의 실제 동작 원리와, 나중에 다른 사람이 "왜 이렇게 짰는지"를 이 로그만 보고 이해할 수 있게.

### 목표

프로덕션 배포 시 Kestrel 프로세스 하나만 뜨도록: `dotnet publish -c Release` 한 번으로 `ClientApp`을 빌드해서 API 바이너리와 같은 출력 폴더의 `wwwroot`에 넣고, `Program.cs`가 그걸 정적 파일로 서빙 + SPA 라우팅 폴백까지 처리하게 만드는 것. 동시에 **개발 모드(`dotnet run`/`dotnet build`)는 절대 느려지면 안 된다** — 이게 이번 작업에서 가장 신경 쓴 제약이었다.

### `Itsm.Api.csproj`에 추가한 것 — publish 전용 MSBuild 타겟

기존에 있던, `ClientApp\**`을 `Compile`/`Content`/`EmbeddedResource`/`None`에서 `Remove`하는 `ItemGroup`(Phase 1부터 있던 것 — node_modules가 일반 MSBuild 아이템으로 잡혀서 빌드가 느려지는 걸 막는 용도)은 그대로 두고, 그 아래에 새 `PropertyGroup` + `Target`을 추가했다:

```xml
<PropertyGroup>
  <SpaRoot>ClientApp\</SpaRoot>
  <SpaDistDir>$(SpaRoot)dist\</SpaDistDir>
</PropertyGroup>

<Target Name="NpmInstallAndBuildSpaForPublish" AfterTargets="ComputeFilesToPublish" Condition="'$(Configuration)' == 'Release'">
  <Message Importance="high" Text="[Itsm.Api] ClientApp(Vite) 프로덕션 빌드 시작: npm install &amp;&amp; npm run build" />

  <Exec Command="npm install" WorkingDirectory="$(SpaRoot)" />
  <Exec Command="npm run build" WorkingDirectory="$(SpaRoot)" />

  <ItemGroup>
    <SpaDistFiles Include="$(SpaDistDir)**" />
    <ResolvedFileToPublish Include="@(SpaDistFiles->'%(FullPath)')" Exclude="@(ResolvedFileToPublish)">
      <RelativePath>wwwroot\%(RecursiveDir)%(Filename)%(Extension)</RelativePath>
      <CopyToPublishDirectory>PreserveNewest</CopyToPublishDirectory>
    </ResolvedFileToPublish>
  </ItemGroup>
</Target>
```

**왜 `AfterTargets="Build"`나 `BeforeTargets="Publish"`가 아니라 `AfterTargets="ComputeFilesToPublish"`인가**: `ComputeFilesToPublish`는 `Microsoft.NET.Publish.targets`에 정의된 타겟으로, `dotnet publish`(또는 `dotnet build -t:Publish`)가 도는 Publish 파이프라인 **내부에서만** 호출된다 — 평범한 `dotnet build`나 `dotnet run`(Debug든 Release든)에서는 이 타겟이 존재 자체를 안 한다. 그래서 여기에 걸어두면 "npm install/build가 `dotnet run` 할 때마다 매번 도는" 문제가 구조적으로 발생할 수 없다. `BeforeTargets="Publish"`도 비슷하게 동작하긴 하지만, `ComputeFilesToPublish` 직후는 "publish될 파일 목록이 이미 계산된 다음" 시점이라 여기서 만든 `ResolvedFileToPublish` 아이템을 그 목록에 얹기에 더 정확한 지점이다. 과거 ASP.NET Core SPA 템플릿(webpack 기반 React/Angular 템플릿)이 쓰던 표준 패턴을 그대로 따른 것.

`Condition="'$(Configuration)'=='Release'"`는 `-c Debug`로 실수로 publish하는 경우까지 막기 위한 이중 안전장치로 추가로 걸어둔 것(AfterTargets만으로도 이미 "publish할 때만" 실행되긴 하지만).

**파일이 실제로 어디로 가는가**: `npm run build`(`tsc -b && vite build`)가 끝나면 `ClientApp/dist/**`를 `ResolvedFileToPublish` 아이템에 직접 추가하고, `RelativePath`를 `wwwroot\%(RecursiveDir)%(Filename)%(Extension)`로 지정한다. 이 방식은 **프로젝트 소스 트리의 실제 `src/Itsm.Api/wwwroot` 폴더에는 아무것도 쓰지 않는다** — `dotnet publish -o <출력폴더>`를 실행했을 때 그 `<출력폴더>\wwwroot\`에만 나타난다. 즉 소스 트리는 빌드 산출물로 더럽혀지지 않고, publish 결과물 폴더에서만 API dll과 wwwroot가 나란히 존재하게 된다.

### `Program.cs`에 추가한 것 — 정적 파일 서빙 + SPA 폴백

`UseHttpsRedirection()` 다음, `UseAuthorization()` 이전에:

```csharp
app.UseDefaultFiles();
app.UseStaticFiles();
```

`UseDefaultFiles`가 `UseStaticFiles`보다 반드시 먼저 와야 한다 — 전자가 "/" 같은 요청을 "index.html을 찾아라"로 내부적으로 재작성(rewrite)한 다음, 후자가 그 경로의 실제 파일을 서빙하는 구조이기 때문. dev 모드에서는 `wwwroot`가 비어있어도 상관없다 — 이 두 미들웨어는 파일이 없으면 그냥 다음 미들웨어로 넘어갈 뿐이고, dev 모드에서는 어차피 Vite 자체 서버(`localhost:5173`)를 따로 띄워서 그쪽으로 접속하니까 이 경로 자체를 안 탄다.

`MapControllers()` 다음에는 폴백을 **두 줄**로 나눠서 등록했다:

```csharp
app.MapFallback("/api/{**path}", () => Results.NotFound());
app.MapFallbackToFile("index.html");
```

**왜 한 줄이 아니라 두 줄인가 (문서에 없어서 이번에 판단한 것)**: `MapFallbackToFile("index.html")`이 내부적으로 쓰는 기본 라우트 패턴(`{*path:nonfile}`)은 경로가 `/api`로 시작하는지 아닌지를 구분하지 않는다. 그래서 이 한 줄만 등록하면, 존재하지 않는 API 경로(예: `/api/does-not-exist`)에 대한 요청도 그대로 `index.html`을 200으로 반환해버리는 흔한 실수가 생긴다(SPA 폴백이 API 404를 잡아먹는 문제). 이걸 막으려고 `/api/{**path}`라는, `"api"`라는 리터럴 세그먼트를 포함해서 더 구체적인 패턴의 fallback을 **먼저** 등록해뒀다. 두 fallback 모두 라우팅 우선순위상 "fallback 엔드포인트"라는 낮은 그룹에 속하지만, 같은 그룹 안에서는 ASP.NET Core 라우팅이 리터럴 세그먼트가 있는(더 구체적인) 템플릿을 와일드카드보다 먼저 매칭시키기 때문에, `/api/foo` 요청은 첫 번째 줄이 잡아서 404를 주고, 그 외 나머지 경로(`/board/123` 같은 React Router 클라이언트 라우트)는 두 번째 줄이 잡아서 `index.html`을 준다. 실제 HTTP 요청으로 두 경우 모두 검증됨(아래 참고).

### `vite.config.ts` — 수정 없음

dev 프록시(`/api` → `http://localhost:5012`)는 이미 Phase 1~4에서 구성돼 있었고 요구사항을 그대로 충족해서 손대지 않았다. 프로덕션에서는 같은 origin에서 서빙되니 이 프록시 설정 자체가 무의미해진다는 주석도 이미 있었다.

### 검증 — dev 모드

- `dotnet build -c Debug`, `dotnet build -c Release` 둘 다 실행 — 두 경우 모두 로그에 npm/vite 관련 출력이 전혀 없었음(순수 `csc`/EF 관련 메시지만). 즉 **publish가 아닌 한 npm이 절대 안 돈다**는 걸 실제로 확인함(내가 직접 `dotnet build itsm.slnx -c Release`로도 재확인 — 경고 0개, 오류 0개, 4.33초).
- `dotnet run --launch-profile Development`(API, 5012)와 `npm run dev`(Vite, 5173)를 각각 띄워서:
  - `curl http://localhost:5173/` → 200, 응답 HTML에 `@vite/client` 스크립트 포함(HMR 정상).
  - `curl http://localhost:5173/api/tickets` → 200, 실제 시드 티켓 JSON 반환. 같은 요청을 5012에 직접 보낸 응답과 바디가 동일 — 프록시가 실제로 포워딩됨을 확인.
- 검증 후 두 프로세스 모두 종료, 포트 해제 확인.

### 검증 — prod 모드

- `dotnet publish -c Release -o <임시폴더>` 실행 → 로그에 `[Itsm.Api] ClientApp(Vite) 프로덕션 빌드 시작...` 메시지가 뜬 뒤 `npm install`(445 packages) → `tsc -b && vite build` 순으로 실제로 실행됨.
- 출력 폴더에 `Itsm.Api.dll`/`Itsm.Api.exe`와 `wwwroot/index.html`, `wwwroot/assets/index-*.js`(574KB), `wwwroot/assets/index-*.css`(62KB), `wwwroot/favicon.svg`가 **같은 폴더**에 함께 존재함을 확인.
- `ASPNETCORE_ENVIRONMENT=Production ./Itsm.Api.exe --urls=http://localhost:5000`로 직접 실행 후:
  - `GET /` → **200**, React `index.html` 반환.
  - `GET /board/some-fake-route`(존재하지 않는 SPA 라우트) → **200**, `index.html` 반환 → 딥링크/새로고침 시 SPA 라우팅 정상 유지됨을 확인.
  - `GET /api/does-not-exist` → **404** → SPA 폴백에 API 404가 잡아먹히지 않음을 확인(위 두 줄 폴백 설계가 의도대로 동작).
  - `GET /api/tickets` → **200**, 실제 DB(LocalDB, 시드 데이터 포함) 조회 결과 정상 반환.
- 검증 후 프로세스 종료, 포트 해제 확인, 임시 publish 출력 폴더도 삭제함(소스 트리에 남기지 않음).

### 검증 중 발견한 것 — `CLAUDE.md` 결정 기록 정정 필요

`CLAUDE.md`의 "결정 기록"에는 "프로덕션 연결 문자열은 아직 미정(`appsettings.json` base는 비워둠)"이라고 적혀 있었는데, 실제로 확인해보니 **`src/Itsm.Api/appsettings.json`(base)에 이미 LocalDB 연결 문자열이 채워져 있었다**(`Server=(localdb)\MSSQLLocalDB;Database=ItsmDb;...`). 언제 어떤 페이즈에서 채워졌는지는 로그에 안 남아있어 불명 — Phase 2~3 어느 시점에 실수로 base에 쓴 것으로 추정. 그 덕분에 이번 prod 모드 검증에서 `/api/tickets`가 500이 아니라 200으로 정상 응답했다(원래는 LocalDB 연결 문자열이 프로덕션 서버에 그대로 남아있으면 안 되니, 실제 배포 환경이 정해지면 반드시 교체해야 한다 — 지금은 로컬 검증에 오히려 도움이 됐을 뿐). `CLAUDE.md`의 해당 문장을 이 사실에 맞게 고쳐뒀다.

### 임의로 정한 것 요약

- `AfterTargets="ComputeFilesToPublish"` + `Configuration=='Release'` 조건 (위에서 자세히 설명)
- SPA 폴백을 `/api/{**path}` 404 가드 + `MapFallbackToFile("index.html")` 두 줄로 분리 (위에서 자세히 설명)

### Phase 1~5 전체 마무리

이걸로 scaffold-request.md의 Phase 1~5가 전부 완료됨. 남은 확인 필요 항목은 `.env.local`의 `VITE_USE_MOCK_TICKETS` mock 스위치를 `CLAUDE.md`에 정식 문서화할지뿐 — 그 외에는 문서 범위 외로 명시된 것들(Entra ID 인증, SignalR, Teams/Power BI 실연동, Blob Storage, 코드 스플리팅 등)만 TODO로 남아있음.

---

## 2026-09-21 — 티켓 상세 페이지 라우트 추가 (완료)

### 목표

게시판 위에 Sheet로 뜨는 티켓 상세를 `/tickets/:id` URL로 딥링크 가능하게 만듦(`App.tsx`에 Phase 4 때부터 "이후 티켓 상세 전용 URL을 추가할 수 있게 미리 구성해둔다"는 주석으로 예고돼 있던 항목).

### 변경 내용

- `App.tsx`: `/tickets/:id` 라우트 추가, 같은 `BoardPage`를 렌더링(상세는 게시판 위에 뜨는 Sheet 구조라서 별도 페이지로 분리하지 않음).
- `features/board/BoardPage.tsx`: `useParams`로 URL의 `id`를 읽어 `openTicketDrawer`를 dispatch → 딥링크로 바로 들어오거나 새로고침해도 해당 Sheet가 열리도록 URL → Redux 동기화. 행 클릭 시 기존 `dispatch(openTicketDrawer(id))` 대신 `navigate(/tickets/${id})`로 변경.
- `features/ticket-detail/TicketDetailSheet.tsx`: Sheet를 닫을 때 `closeTicketDrawer` dispatch와 함께 `navigate("/")`로 URL도 되돌림. "연관 티켓" 열기 버튼도 `dispatch(openTicketDrawer(...))` 대신 `navigate`로 바꿔 URL과 Redux 상태가 항상 일치하도록 함.

### 임의로 정한 것과 이유

- 티켓 상세를 별도의 풀페이지 라우트로 만들지 않고, 기존 Sheet(오버레이) 구조를 그대로 유지한 채 URL만 동기화하는 방식을 선택함 — 이미 구현되어 있는 Sheet UI/UX를 바꾸지 않으면서 딥링크만 추가하는 게 가장 작은 변경이라고 판단.

### 검증

- `npx tsc -b --noEmit` 통과.
- `npx oxlint`(변경된 3개 파일 대상) 통과.
- dev 서버(`localhost:5173`)에 curl로 `/`, `/tickets/123` 둘 다 200 응답 확인(Vite SPA fallback 정상 동작).
- 브라우저에서의 실제 클릭 → URL 변경 → 새로고침 유지 → 닫기 시 URL 복귀 동작은, 이번 세션에는 브라우저 자동화 도구가 연결되지 않아 사용자에게 수동 확인을 요청함(아직 결과 회신 없음).

### 다음에 이어갈 것

- (기존과 동일) Entra ID 인증, SignalR 실시간 업데이트, Teams/Power BI 실연동, Blob Storage 실업로드, `export`/`export/powerbi` 실구현, 코드 스플리팅 등은 여전히 문서 범위 외 TODO로 남아있음.

## 2026-12-04 — 참조자 역할 통합 + 기능별 폴더 재구성 (완료)

### 참조자 역할(CC/감독) 통합
- `ObserverRole` enum과 `TicketObserver.Role` 컬럼 제거, 마이그레이션 `RemoveObserverRole`(Role 컬럼만 삭제, 기존 참조자 행 유지). 이미 참조자인 사람을 다시 POST하면 변경 없이 성공(멱등).
- 프론트 `ObserverPicker`는 역할 배지/전환 없이 "+ → 사람 선택" 하나로 단순화.

### 기능별 폴더 재구성
- 백엔드 `Controllers/Services/Contracts` → `Features/<기능>/`(Board, Tickets, StatusWorkflow, Sla, Assignees, Observers, Comments, SavedViews, Export) + `Shared/`. `TicketService`(862줄)를 기능별 서비스로 분할. API URL·동작·DB 스키마 변화 없음.
- 프론트 `api/`, `components/domain/`, `components/layout/`, `features/ticket-detail/` → 백엔드와 같은 이름의 `features/<기능>/`(컴포넌트 + api.ts + types.ts) + `shared/`. Redux `uiSlice` 제거(상세 모달은 URL 기준).
- 상세 구조와 초안 대비 차이는 `PROJECT_SUMMARY.md` 12장, 결정 이유는 `CLAUDE.md` 결정 기록 참고.

### 검증
- 백엔드: `dotnet build -c Release` 경고·오류 0, `dotnet ef migrations has-pending-model-changes` → 변경 없음. 별도 임시 DB(`ItsmSmokeTest`, 확인 후 삭제)로 API를 5099 포트에 띄워 전 엔드포인트 curl 확인(성공, 400 잘못된 enum/전이, 404, 409 담당자→참조자, 501 export 스텁, `/api` 미존재 경로 404).
- 프론트: `npx tsc -b --noEmit` 통과, `npx oxlint src` shadcn 기존 경고 외 0, `npm run build` 통과.
- 미검증: 브라우저 실제 클릭 동작(상세 모달 열기/닫기 URL 이동, 새 티켓 생성 후 자동 열기 등). Debug 빌드는 당시 실행 중이던 API 프로세스가 출력 파일을 잠그고 있어 Release로만 빌드했다.

## 2026-12-07 — 현재 로그인 사용자 + 새 티켓 작성 모드 + UTC 시각 처리 (완료, 커밋 `0ee35e3`)

### 현재 로그인 사용자
- `Shared/Auth/ICurrentUser`: `oid` 클레임 → `User.EntraObjectId`, 없으면 이메일로 `User` 매칭. `DevAuthenticationHandler`는 `DevAuth:Enabled=true`(`appsettings.Development.json`)일 때만 등록.
- 상태 변경자·댓글 작성자·저장된 뷰 소유자·티켓 등록자는 요청 바디 대신 서버가 현재 사용자로 기록. 요청자·담당자·참조자는 계속 바디로 지정.
- `GET /api/me` 추가, 프론트 `useMeQuery()`로 헤더 표시·"내 담당" 뷰에 사용. `CURRENT_USER_ID` 상수 제거.

### 새 티켓 = 상세 모달의 작성 모드
- `CreateTicketDialog` 제거, `/tickets/new`에서 `NewTicketForm`으로 작성. `CreateTicketRequest.Assignees`로 담당자·참조자까지 한 번의 POST, 성공 시 `/tickets/{id}`로 replace 이동. `AssigneePicker` 공용화.

### 시각 처리
- `AppDbContext.ConfigureConventions`로 `DateTime`을 `Kind=Utc`로 읽어 응답에 `Z` 포함(브라우저가 KST로 오해석해 9시간 이르게 보이던 문제). `format.ts`는 Intl API 기반, 로케일은 `<html lang>`.

## 2026-12-08 — VS 편집기 지원 + 상세 활동 내역 개선 (완료, 커밋 `216fea7`, `eb1c412`)

- `ClientApp/ClientApp.esproj` 추가: `Itsm.Api.csproj`가 `ClientApp\**`를 Remove해서 VS가 .ts/.tsx를 "기타 파일"로 열던 문제. `ShouldRunNpmInstall`/`ShouldRunBuildScript`=false라 빌드·배포 파이프라인 영향 없음.
- 활동 내역: 최신순 표시, 댓글 입력창을 위로, `전체 / 댓글 / 상태 변경` 필터(건수), 최근 20건 + "이전 활동 더 보기". 화면에서만 자르고 서버 페이징은 아님.

## 2026-12-09 ~ 12-10 — 동시 수정 충돌 감지 (완료, 커밋 `81e1fec`, `a169ca1`, `41ad102`)

### 목표
"내가 보는 동안 다른 사람이 바꿨다"를 알려주는 것까지. 바뀐 내용 비교·재적용 UI, 자동 재시도는 이 규모에 과하다고 판단해 범위에서 뺐다(2단계까지 만든 뒤 3단계에서 축소).

### 1단계 — 서버 안 경합 차단
- `Ticket.RowVersion`(SQL Server `rowversion`, 마이그레이션 `AddTicketRowVersion`). 저장 직전 끼어들기는 EF Core가 `DbUpdateConcurrencyException`으로 감지.
- `Shared/ConcurrencyConflictFilter`(전역 MVC 필터)가 409 `{ code: "VersionConflict", message }`로 변환.
- `AutoCloseBackgroundService`: 티켓마다 다시 읽고 따로 저장, 충돌 시 그 티켓만 건너뜀(후보 선정 후 사용자가 재오픈한 티켓을 Closed로 덮어쓰던 문제 수정).
- `AssigneeService.RemoveAssigneeAsync`: 여러 번의 `SaveChanges`를 트랜잭션으로 묶음.

### 2단계 — 버전 노출 + If-Match
- 상세 DTO에 `version`(base64). `PATCH /api/tickets/{id}`, `PATCH /api/tickets/{id}/status`가 `If-Match`를 선택적으로 받음 — 없거나 `*`면 검사 안 함, 형식 오류 400, 불일치 409. 버전 비교는 업무 규칙 검사보다 먼저(낡은 화면 요청을 400이 아닌 409로 안내).

### 3단계 — 프론트 적용 + 최소안으로 축소
- `StatusSection`이 보던 `ticket.version`을 `If-Match`로 전송(`shared/api/versionConflict.ts`). 409 `VersionConflict`면 "다른 사용자가 먼저 수정했어요" 토스트 + 티켓 쿼리 재조회.
- 축소한 것: 409 응답의 최신 상세(`current`)와 ETag 헤더 제거, 목록 DTO의 `version` 제거, 벌크 상태 변경은 검사 안 함.

### 검증 (2026-12-11 재확인)
- `dotnet test itsm.slnx` 15개 전부 통과 (`tests/Itsm.Api.Tests/Concurrency`: LocalDB 실행마다 임시 DB, `InterleaveBeforeSaveInterceptor`로 저장 직전 경합 재현, WebApplicationFactory HTTP 테스트).
- 프론트 `npx tsc -b` 에러 0.
- 미검증: 브라우저 두 개로 실제 충돌 토스트가 뜨는지 수동 확인.

### 남겨 둔 것
- 필드 편집 UI가 없어 `updateTicket`/`useUpdateTicketMutation`의 `version` 인자는 준비만 됨 — 화면을 만들 때 `StatusSection`과 같은 방식으로 연결.
- 담당자·참조자·댓글 API는 `If-Match`를 받지 않음(담당자·참조자 변경은 `UpdatedAt`을 바꾸므로 버전은 올라감).
- 테스트 프로젝트 빌드 시 `System.Security.Cryptography.Pkcs` 9.0.11 취약점 경고(NU1902/NU1903, 간접 참조) — 패키지 업데이트로 정리 필요.

## 2026-12-11 — 인증/권한 방향 논의 (결정, 내부 메모만 구현 — 아래 다음 항목)

- **Entra ID는 로그인(신원 확인)만 담당**. 앱 등록은 ITSM 전용으로 따로 만들되 로그인 기본 권한만 사용. 다른 사내 앱의 앱 등록을 공유하지 않음(권한 섞임·토큰 audience 공유·운영 결합 문제).
- **전역 역할(상담원/관리자/요청자) 없음**. 누구나 요청자도 담당자도 될 수 있고, 요청자·담당자·참조자는 티켓마다 정해지는 관계(기존 `RequesterId`/`TicketAssignee`/`TicketObserver`). `User.Role` 컬럼은 추가하지 않는다.
- 필요해지는 것: 첫 로그인 시 `User` 자동 생성(JIT), 관리자 페이지(SLA 정책) 접근자는 설정의 관리자 이메일 목록 정도로.
- **내부 메모 = 그 티켓 담당자들끼리의 대화**. 담당자만 작성·조회, 담당자에서 빠지면 안 보이고 새로 지정되면 이전 것까지 보임. 참조자에게도 안 보임(참조자는 요청자 쪽 사람일 수 있어서 — 내부 메모가 필요한 사람은 담당자로 지정).
- 미정: 게시판 목록을 전 직원이 다 볼지, 상태 변경·담당자 지정을 담당자만 할지.

## 2026-12-11 — 내부 메모를 담당자에게만 공개 + "내부 대화" 탭 (완료)

### 백엔드
- `Features/Comments/InternalNoteAccess.CanView(assignees, userId)`: 판단 기준은 "이 티켓의 담당자인가" 하나.
- 상세(`TicketService.GetTicketDetailAsync`): `ICurrentUser`를 주입받아 현재 사용자로 판단. 상세는 담당자·참조자·상태 변경 API도 변경 후 응답으로 돌려주므로 호출자마다 사용자를 넘기지 않고 여기서 정한다. 담당자가 아니면(비로그인 포함) `Timeline`에서 내부 메모를 빼고, `TicketDetailDto.CanViewInternalNotes`로 알려준다.
- `GET /api/tickets/{id}/comments`: 같은 기준으로 내부 메모 제외(비로그인은 공개 댓글만).
- `POST /api/tickets/{id}/comments`: 담당자가 아닌데 `IsInternal=true`면 **403**(`ServiceErrorType.Forbidden` 신설), 내부 메모에서 담당자가 아닌 사람을 멘션하면 400(멘션해도 그 사람은 메모를 볼 수 없으므로).

### 프론트
- `CommentTimeline`: 필터 `전체 / 댓글 / 내부 대화 / 상태 변경`. "내부 대화" 탭은 `canViewInternalNotes`일 때만 보이고, "댓글"은 공개·내부를 모두 포함. 보던 중 담당자에서 빠지면 전체 탭으로 돌아간다.
- `CommentComposer`: 담당자에게만 공개/내부 토글이 보인다. 내부 메모 모드에서는 멘션 후보가 이 티켓 담당자뿐. 안내 문구를 "이 티켓 담당자들끼리만 보여요(요청자·참조자는 볼 수 없음)"로 변경.

### 검증
- `dotnet test itsm.slnx -c Release` 21개 통과(신규 `tests/Itsm.Api.Tests/Comments/InternalNoteAccessTests.cs` 6개: 담당자 조회, 요청자·참조자·무관한 사용자·비로그인 제외, 담당자 교체 시 가시성, 비담당자 작성 403, 비담당자 멘션 400, 공개 댓글은 누구나). 실행 중이던 API 프로세스가 Debug 출력을 잠그고 있어 Release로 실행.
- 프론트 `npx tsc -b` 에러 0, `oxlint`(comments·tickets) 0.
- 미검증: 브라우저 실제 화면. 개발용 인증은 `DevAuth:UserEmail` 한 사람으로 고정이라, 비담당자 화면은 그 값을 바꿔 API를 재시작해야 확인 가능.

## 2026-12-14 — 관리자 권한 + 관리자 페이지 (완료)

사용자 결정: 관리자 판단은 DB `User.IsAdmin` 컬럼(12-11 논의의 "설정 파일 이메일 목록" 대신 — 화면에서 지정/해제하려고). 첫 버전 범위는 SLA 정책 편집, 관리자 지정 화면, 설정 변경 이력, 일반 설정 저장소. 소급 적용 여부는 답이 없어 현재 동작(소급 적용) 유지.

### 백엔드 (`Features/Admin`, 마이그레이션 `AddAdminSettings`)
- `User.IsAdmin` 추가, 신규 테이블 `AppSettings`(key-value), `SettingChangeLogs`(감사 로그).
- `AdminOnlyAttribute`: 비로그인 401, 비관리자 403. `AdminController`(`/api/admin/...`) 전체에 적용.
- `AdminBootstrap`: 관리자가 0명일 때만 `Admin:BootstrapEmails`의 사용자를 관리자로(Program.cs 기동 시, 모든 환경).
- `AdminService`: SLA 정책 수정(범위 검사), 전역 설정 수정(`AppSettingDefinitions` 기준 검사), 관리자 지정/해제(마지막 관리자 해제 409, 멱등), 변경 이력 조회. 바뀐 값마다 `SettingChangeLog` 한 행.
- `AutoCloseBackgroundService`: 고정 1시간 주기 → 설정 `AutoClose.IntervalMinutes`(기본 60)를 매 주기 읽음.
- `GET /api/me`에 `isAdmin`.

### 프론트 (`features/admin`)
- `/admin` 라우트, 헤더에 관리자에게만 "관리자" 버튼. 탭(`?tab=`): SLA 정책(행별 편집·저장·되돌리기) / 일반 설정(서버 정의 목록 그대로) / 관리자(지정·해제, 본인 해제 시 확인) / 변경 이력(최신 200건, 한글 표시).
- SLA 정책 저장 시 티켓 쿼리 무효화 → SLA 초과 표시 즉시 갱신.

### 검증
- `dotnet test -c Release` 30개 통과(신규 `Admin/AdminServiceTests.cs` 9개: 부트스트랩, 마지막 관리자, 멱등·이력, SLA 변경 이력·범위 검사, 전역 설정 기본값/변경/범위/없는 키). 사용자가 띄워 둔 API가 Debug 출력을 잠그고 있어 Release로 빌드·마이그레이션 생성.
- 새 빌드를 5099 포트로 따로 띄워 실제 API 확인(개발 DB `ItsmDb`에 마이그레이션 적용됨): 김진운 부트스트랩 관리자 지정, 400/409 검증, Account/Normal 해결 목표 72→8760h에서 SLA 초과 8→5건, 되돌려 8건. `DevAuth__UserEmail`을 이서연으로 바꿔 띄우면 `/api/admin/*` 403. 이 확인 과정에서 개발 DB에 SLA 정책 변경 이력 몇 행이 남음(값은 원래대로 복구).
- 프론트 `npx tsc -b` 에러 0, `oxlint`(admin) 0.
- 미검증: 브라우저 실제 화면.
- (같은 날 후속) 관리자 페이지 탭이 내용과 한 줄로 나란히 붙던 문제 수정: shadcn `tabs.tsx`/`separator.tsx`가 Base UI식 변형(`data-horizontal:`, `data-active:`)을 쓰는데 이 프로젝트는 Radix라 `data-orientation`/`data-state` 속성만 있어 전혀 매칭되지 않았다(Tabs 루트가 flex-row로 남고, 선택 탭 표시도 안 됨). `data-[orientation=…]:`, `data-[state=active]:`로 치환. 관리자 페이지 탭 막대는 전체 폭 밑줄 탭(게시판 뷰 탭과 같은 모양) + 아래로 내용. 앞으로 `npx shadcn add`로 받는 컴포넌트도 같은 변형을 쓰면 같은 치환이 필요하다.

## 2026-12-14 — 상세 모달 "저장" 버튼 방식 + 일괄 작업 확인 단계 (완료)

배경: 담당자 지정·변경 때 메일을 보낼 예정인데, 고르는 즉시 반영되면 실수로 누른 사람에게도 메일이 가고 한 번 손볼 때 여러 통이 간다(사용자 지적). 사용자 결정: 상태 변경도 저장 버튼에 포함, 일괄 작업도 확인 단계, 기존 개별 API는 남김.

### 백엔드
- `PATCH /api/tickets/{id}` 확장: 상태·핑퐁 사유·담당자(전체 목록)·참조자(전체 목록)를 한 트랜잭션으로. 전부 검사 후 적용, 변경 없으면 저장 안 함. 현재 사용자 필요.
- 규칙 분리: `StatusChange.Apply`(PATCH /status와 공용, `StatusWorkflowService`는 이걸 호출만), `AssigneeSync`, `ObserverSync`.
- `AddAssigneeAsync` 버그 수정: IsPrimary=false로 다시 추가하면 기존 대표가 풀리던 것, 담당자 없던 티켓에 대표 없이 추가되던 것(게시판 일괄 지정 경로).

### 프론트
- `useTicketEdits`(저장 전 변경), 상세 모달 하단 저장 바(변경 요약·취소·저장), 섹션별 "변경됨", 닫기/이동 확인, `beforeunload`.
- 재오픈 사유: prompt → 상태 아래 입력칸. 해결됨 박스의 "재오픈/지금 종료"도 저장 전 변경으로.
- 버전 충돌(409) 시 편집을 버리고 최신 내용 다시 불러옴.
- `BulkActionBar`: 상태·담당자 일괄 작업 모두 확인 다이얼로그("N건 적용"), 재오픈 사유는 같은 다이얼로그.

### 검증
- `dotnet test -c Release` 39개 통과(신규 `Tickets/TicketSaveTests.cs` 7개, `Assignees/AddAssigneeTests.cs` 2개).
- 새 빌드를 5099 포트로 띄워 실제 API 확인: 참조자 추가 저장 200 → 같은 옛 버전으로 다시 저장 409 VersionConflict → 허용 안 되는 전이 400 → 원래대로 되돌림 200(개발 DB 티켓 id 2의 참조자를 잠깐 바꿨다가 복구, `UpdatedAt`은 바뀜).
- 프론트 `npx tsc -b` 0, `oxlint` 0. 미검증: 브라우저 실제 화면.

## 2026-12-14 — 쓰지 않는 개별 API 삭제 (완료)

상세 모달이 "저장"(`PATCH /api/tickets/{id}`)으로 바뀌면서 화면 어디에서도 부르지 않게 된 API를 지웠다.

- 삭제: `DELETE /api/tickets/{id}/assignees/{userId}`(`AssigneeService.RemoveAssigneeAsync`), `POST`/`DELETE /api/tickets/{id}/observers`(`ObserversController`, `ObserverService` 전체 + DI 등록). 프론트 `features/observers/api.ts` 삭제, `features/assignees/api.ts`는 일괄 지정이 쓰는 `addAssignee`만 남김.
- 남김: `PATCH .../status`(게시판 일괄 상태 변경), `POST .../assignees`(게시판 일괄 담당자 지정).
- 테스트: 담당자 해제 API로 "중간 저장 후 충돌 시 롤백"을 확인하던 `TicketConcurrencyTests`의 테스트를 같은 상황을 저장 API(`UpdateTicketAsync`로 담당자 교체)로 재현하도록 바꿨다. 39/39 통과.

## 2026-12-14 — 티켓 첨부파일 업로드 (완료)

- 사용자 결정: 상세 모달 "첨부파일" 섹션, 고르면 바로 업로드(저장 버튼과 별개), 삭제는 올린 사람·담당자·관리자. 저장 위치는 답이 없어 추천안(서버 로컬 폴더 + `IAttachmentStorage`로 분리)으로 진행.
- 백엔드 `Features/Attachments`(Storage/Rules/Dtos/Service/Controller), 상세 DTO에 `Attachments`, 관리자 설정 `Attachments.MaxFileSizeMB`, 마이그레이션 `AddAttachmentStorage`(BlobUrl → StorageKey 이름 변경 + ContentType).
- 프론트 `features/attachments`(AttachmentSection: 파일 고르기·끌어다 놓기·내려받기 링크·삭제 확인 창), `apiFetch` FormData 지원, `formatFileSize`.
- 검증: 테스트 43/43 통과(첨부 4건 추가), `tsc -b`·oxlint 통과. Release 빌드를 5099 포트로 띄워 개발 DB(ItsmDb, 마이그레이션 적용됨)의 티켓 2번에 올리기 200 → 내려받기(attachment·nosniff·내용 일치) → 다른 티켓 id로 내려받기 404 → .bat 거부 400 → 삭제 200(파일도 삭제) 확인. 한글 파일 이름은 UTF-8 multipart로 보냈을 때 저장·내려받기 이름 모두 정상(Windows curl `-F`는 이름을 ANSI로 보내 깨짐 — 브라우저는 UTF-8이라 해당 없음). 테스트로 올린 파일은 모두 삭제했다. 브라우저 화면은 직접 확인하지 못했다.

## 2026-12-14 — 티켓 생성 알림 메일 (완료)

- 범위(사용자 결정): 티켓 생성 시 등록자·요청자·담당자·참조자 전원에게 메일. Teams 개인 알림은 Entra ID 이후.
- SMTP는 다른 사내 시스템의 것을 같이 쓴다(포트 25). 호스트·계정·비밀번호는 저장소에 넣지 않고 개발은 user-secrets(UserSecretsId 추가), 운영은 환경 변수.
- 백엔드 `Features/Notifications`: EmailQueue(대기열) + EmailDispatchService(백그라운드 MailKit 발송, 30초·2분 재시도), TicketNotificationService(받는 사람·역할 계산, RedirectTo 안전장치), TicketCreatedContent(HTML/텍스트 본문). `TicketsController.CreateTicket`에서 호출.
- 같이: EnumLabels를 화면 문구와 일치(게시판 그룹 머리글도 바뀜), MailKit 의존성의 취약한 Pkcs 9.0.11 → 10.0.16 고정.
- 검증: 테스트 46/46(알림 3건 추가, 가짜 대기열). 발신 주소는 `noreply@vatechewoo.com`(appsettings), 개발은 `RedirectTo`로 김진운 주소에만 보내도록 설정. Release 빌드를 5099로 띄워 테스트 티켓 HD-1048(요청자 이서연, 대표 담당자 박지훈, 참조자 최유진, 등록자 김진운, 긴급)을 만들고 4통 모두 SMTP가 받아들인 것을 로그로 확인. 개발 DB에 HD-1048이 남아 있다.

## 2026-12-15 — Entra ID SSO (브라우저 쿠키 로그인) 코드 (앱 등록 대기)

- 방식(사용자 결정): 브라우저는 서버 쿠키(BFF), 모바일·에이전트는 나중에 Bearer 입구를 따로 추가. 토큰 통일(MSAL.js)은 브라우저에 토큰이 남아 XSS 시 유출되므로 택하지 않음. 앱 등록은 ITSM 전용으로 새로 만들기로 함(기존 앱 재사용하면 토큰 대상·암호·권한이 섞임).
- 백엔드: Microsoft.Identity.Web 4.19.0, `Shared/Auth/EntraAuthentication`(OIDC 코드 흐름, `/api`는 401/403, 쿠키 8시간 슬라이딩), `Features/Auth/AuthController`(login/logout), 전역 FallbackPolicy 로그인 필수, `CurrentUser` 첫 로그인 자동 등록. `Microsoft.Bcl.Cryptography` 10.0.16 고정(취약점).
- 프론트: `client.ts` 401 → `/api/auth/login?returnUrl=`(30초 내 반복 방지), 헤더 이름 메뉴에 로그아웃. vite 프록시 `changeOrigin: false` + `/signin-oidc`, `/signout-callback-oidc`.
- 검증: 테스트 49/49(자동 등록 3건 추가). 가짜 ClientId(테넌트 organizations)로 5099에 띄워 확인 — `/api/tickets`·`/api/me`·`/api/admin/users` 401, `/api/auth/login` → login.microsoftonline.com(redirect_uri `http://localhost:5173/signin-oidc`, code+PKCE), `/tickets/12` 직접 접속 → Entra 로그인, 로그아웃 → Entra logout. 실제 로그인 왕복은 앱 등록 후 확인 필요.

## 2026-12-15 — 알림 메일 시각을 받는 사람 시간대로 (완료)

- 배경: 해외 법인 직원(같은 Entra 테넌트 — Jira·Confluence와 같은 SSO, 도메인은 @vatechamerica.com 등)도 사용. IT 상담원은 약 100명 그대로.
- `User.TimeZone`(IANA, 마이그레이션 `AddUserTimeZone`), `PUT /api/me/timezone`, `/api/me`에 `timeZone`. 프론트 `useSyncMyTimeZone()`(App.tsx)이 브라우저 시간대가 저장값과 다를 때만 저장.
- 메일 "접수 시각" = 받는 사람 시간대 + `(GMT±h)` 오프셋(`Shared/TimeZones`). 모르면 `Notifications:TimeZone`(한국).
- 검증: 테스트 54/54(시간대 5건 추가 — 뉴욕/기본/잘못된 값, 오프셋 표기, 서머타임). 개발 모드 5099에서 `PUT /api/me/timezone` 유효 204·무효 400, `/api/me` 반영 확인(개발 DB에 마이그레이션 적용됨, 김진운 = Asia/Seoul).
- 마이그레이션은 실행 중인 API가 bin/Debug를 잠가서 `dotnet ef ... --configuration EfTool`로 생성(bin/EfTool, gitignore).

## 2026-12-15 — 다국어 1단계: 화면 문구 한국어·영어 (완료)

- i18next + react-i18next. `shared/i18n`(locales/en.ts 키 기준, ko.ts는 같은 키 강제), 282개 키. 66개 파일의 화면 문구를 `t()`로 교체(사람 입력·이름·mock 데이터는 그대로).
- 언어 결정: 서버 `User.Locale`(마이그레이션 `AddUserLocale`, `PUT /api/me/locale`) → localStorage → 브라우저 언어. 헤더 이름 메뉴에 언어 선택. 언어 변경 시 `LanguageRoot`가 앱을 다시 그림, `<html lang>` 동기화.
- enum 라벨·게시판 옵션 라벨은 getter(`labelRecord`)로 — 기존 사용처 그대로. 게시판 그룹 머리글은 서버 key로 화면에서 번역.
- 모든 API 요청에 `Accept-Language` (2단계 서버 번역 준비).
- 검증: `tsc -b` 통과(잘못된 키는 컴파일 에러 확인), oxlint 경고 없음(components/ui 기존 경고 제외), vite 프로덕션 빌드 통과, 영어·한국어 문구 출력·단복수 확인(키 수 282=282), 백엔드 테스트 54/54. **브라우저로 직접 화면을 열어 본 확인은 아직 안 함.**
- 남은 단계: 서버 오류 메시지·관리자 설정 문구(2), 알림 메일 언어(3).
- 참고: npm audit에 기존 취약점 22건(대부분 shadcn CLI·vite 개발 서버 등 개발 도구, 실행 시 포함되는 것은 react-router) — 이번 작업과 별개로 정리 필요.

## 2026-12-16 — 다국어 2단계: 서버 문구 한국어·영어 (완료)

- 요청 언어: `UseRequestLocalization`(Accept-Language만, 지원 ko/en, 기본 ko). 요청 밖은 `DefaultThreadCurrentUICulture = ko`.
- `Shared/Localization/Messages.cs`: 서버 오류 메시지 57곳(16개 파일)을 한국어·영어 쌍 문구로 교체. resx 대신 C# 쌍 — 한쪽 누락 시 컴파일 에러.
- 관리자 일반 설정 정의의 이름·설명·단위를 `LocalizedText`로(응답에는 요청 언어 쪽만). 프론트 수정 없음.
- 대상 외: 로그·예외 메시지, 게시판 그룹 label(화면 번역), DB에 저장되는 시스템 상태 변경 사유 2개(영어 화면에서도 한국어로 보임 — 남은 일).
- 검증: 테스트 61/61(언어 테스트 7건 추가 — en, en-US, ko, 헤더 없음, fr → 오류 메시지 / 관리자 설정 이름 en·ko / LocalizedText). 실행 중인 API가 bin/Debug를 잠가서 `-c EfTool`로 빌드·테스트. 브라우저 화면 확인은 안 함.

## 2026-12-16 — 다국어 3단계: 알림 메일을 받는 사람 언어로 (완료)

- 메일 언어 = 받는 사람의 `User.Locale`(없으면 한국어). `NotificationRecipient`에 `Locale` 추가, 역할은 문자열 대신 `NotificationRole` enum.
- `TicketCreatedContent`: 제목·안내 줄·표 항목·"요청 내용"·"티켓 열기"·바닥글을 한국어·영어 쌍으로(`LocalizedText.For`). 날짜 형식은 InvariantCulture로 고정.
- `EnumLabels`를 `LocalizedText`로 — 게시판 그룹 머리글은 요청 언어(`.Current`), 메일은 받는 사람 언어.
- 검증: 테스트 62/62(메일 언어 1건 추가 — en 받는 사람은 영어 제목·본문, ko·미설정은 한국어, 사람이 쓴 제목은 그대로). 실제 SMTP 발송·메일 클라이언트 표시는 확인 안 함.

## 2026-12-16 — 시스템 상태 변경 사유 번역 (완료)

- 문제: 자동 종료·SLA 정지 자동 해제 이벤트의 사유가 `Reason`에 한국어 문장으로만 저장돼 영어 화면 활동 내역에도 한국어.
- `TicketStatusEvent.SystemReason`(enum `SystemReason`: AutoClosed / SlaPauseAutoReleased, 문자열 저장) + `SystemReasonValue`(자동 종료 일수). 마이그레이션 `AddStatusEventSystemReason` — 기존 이벤트는 문장과 정확히 같은 것만 코드로 채움(자동 종료는 문장에서 일수 추출). 한국어 문장은 감사 기록용으로 계속 저장.
- 상세 타임라인 DTO에 `systemReason`/`systemReasonValue`, 프론트 `CommentTimeline`이 코드로 번역(영어는 단복수). 코드가 없거나 일수가 없으면 저장된 문장 그대로.
- 검증: 테스트 63/63(자동 해제 시 코드 저장·상세 DTO 노출 1건 추가, 마이그레이션은 테스트 DB에 적용됨). 채우기 SQL을 LocalDB에서 예시 문장으로 실행해 AutoClosed 3/14·SlaPauseAutoReleased·사람 입력 사유 미변경 확인. `tsc -b`·oxlint 통과. 개발 DB(ItsmDb)는 API 재시작 시 마이그레이션 적용. 브라우저 화면 확인은 안 함.

## 2026-12-21 — 로그아웃 후 화면 `/signed-out` (완료)

- 문제: 로그아웃 → `/` → `/api/me` 401 → 곧바로 다시 Microsoft 로그인 화면이라 로그아웃된 걸 볼 수 없었다.
- 서버: `AuthController.Logout`의 SignOut RedirectUri `/` → `/signed-out`(개발용 인증은 그대로 `/`). `Program.cs`의 `MapFallbackToFile("index.html")`에 `.AllowAnonymous()` — FallbackPolicy 때문에 `/signed-out` 딥링크가 서버에서 먼저 로그인으로 가던 것 방지(index.html엔 데이터 없음, API는 그대로 로그인 필수).
- 프론트: `features/auth/SignedOutPage.tsx`(API 호출 없음, "다시 로그인" = `/api/auth/login?returnUrl=/`). `App.tsx`를 `/signed-out` + `SignedInApp`(시간대·언어 동기화 훅 + 기존 라우트)으로 나눔. locales `auth.signedOut.*`(ko/en).
- 검증: `tsc -b` 통과, API 빌드(실행 중인 API가 bin/Debug를 잠가서 별도 출력 폴더로) 경고·오류 0, 테스트 82/82. 실제 Entra 로그아웃 왕복·브라우저 화면 확인은 안 함.

## 2026-12-21 — 아바타에 Microsoft 365 프로필 사진 (완료)

- 백엔드 `Features/Users`: `GET /api/users/{id}/photo` — `GraphUserPhotoSource`(앱 권한, MSAL 클라이언트 자격 증명)가 Graph `photos/96x96/$value` → 없으면 `photo/$value`. oid 없으면 이메일로. `UserPhotoService`가 메모리에 사진 6시간·사진 없음 1시간·오류 5분. 브라우저 캐시는 사진 1시간·404 5분(처음엔 사진 없음도 6시간·1시간 — 이메일을 고쳐도 서버가 예전 "사진 없음"을 기억해 반영 안 되는 걸 보고 줄임).
- 프론트 `shared/components/UserAvatar.tsx`(사진 → 실패 시 첫 글자) — 헤더·게시판 대표 담당자·담당자/참조자 칩 4곳 교체.
- API 테스트 호스트 2개가 `DevAuth:Enabled=true`를 직접 지정(개발 설정에서 DevAuth를 끄면 13건이 401로 깨졌음).
- 검증: 테스트 85/85(사진 3건 추가). `tsc -b` 통과. 새 빌드를 5099 포트(DevAuth + 실제 ClientSecret)로 띄워 실제 Graph 확인 — 사용자 1: 200 image/jpeg 2.9 KB(두 번째는 메모리에서 0.02초), 시드 사용자 2·3(@company.com, Entra에 없음): 404 + 캐시 헤더. 브라우저 화면은 확인 안 함.

## 2026-12-21 — 우선순위 제거, SLA는 카테고리별 해결 시간만 (완료)

- 사용자 결정: 우선순위(보통/긴급)가 의미 없음 → 제거. SLA는 카테고리당 1행(해결 목표 + 자동 종료), 이전 값은 보통 행, 최초 응답 시간도 제거.
- 백엔드: `TicketPriority` enum, `Ticket.Priority`, `SlaPolicy.Priority`/`FirstResponseHours` 삭제. 마이그레이션 `RemovePriority`(긴급 행 삭제 → 컬럼 삭제 → `IX_SlaPolicies_CategoryId` 유니크, Down은 긴급 행 재생성). SLA 조회 키 `(CategoryId, Priority)` → `CategoryId`. 게시판 필터·정렬·그룹, 상세·생성 DTO, 관리자 SLA API, 메일 `[긴급]`·우선순위 줄, `EnumLabels.Priority`, 관련 오류 메시지 2개 삭제.
- 프론트: 게시판 컬럼·필터·Group by/Sort 옵션, 새 티켓 필수 항목, 상세 머리말·상세 정보, 관리자 SLA 표(카테고리·해결 목표·자동 종료), `PriorityDot`, `PRIORITY_META`, locales 삭제. 예전 저장된 뷰의 `priority`는 버리고, 예전 SLA 변경 이력은 `legacyPriority` 문구로 표시.
- 검증: 테스트 84/84(범위 검사 케이스 4→3, 우선순위 그룹 → 예전 groupBy는 그룹 없음 확인으로 교체, 메일 제목·본문). `tsc -b`, oxlint, vite build 통과. 마이그레이션은 임시 DB에서 Up(14→7행, 바꿔 둔 보통 값 50h 유지) → Down(보통 7 + 긴급 7, 최초 응답 8/2) → Up 확인. 새 빌드를 임시 DB로 5099에 띄워 확인: 목록에 priority 없음, `groupBy=priority&priority=Urgent&sortBy=priority` → 200·그룹 없음, SLA 7행(72h/3d), priority를 보낸 생성 요청도 201. 개발 DB(ItsmDb)는 아직 이전 상태 — API 재시작 시 마이그레이션 적용. 브라우저 화면 확인은 안 함.

## 2026-12-23 — 첨부를 파일 업로드에서 링크로 변경 (완료)

- 사용자 결정: 파일을 직접 저장하지 않고 링크로 받는다(회사에서 대부분 SharePoint 사용). 도메인은 제한하지 않음(임의 판단).
- 백엔드: `TicketAttachment` = Name·Url·AddedBy·AddedAt. `POST .../attachments`가 `{ url, name? }`, 내려받기 API·`IAttachmentStorage`·`Attachments:RootPath`·관리자 설정 `Attachments.MaxFileSizeMB` 삭제. 마이그레이션 `AttachmentLinks`가 기존 행을 `TicketAttachments_FileBackup`으로 옮김(파일은 `App_Data/attachments`에 그대로).
- 프론트: 첨부 링크 섹션(링크 + 표시 이름 입력, 새 탭 열기), 문구 ko/en, `apiFetch`의 FormData 지원·`formatFileSize` 삭제.
- 검증: 테스트 113/113, `tsc -b`·oxlint 오류 없음. 개발 DB 복사본에서 마이그레이션 Up(3행 백업) → Down(3행 복원) → Up 확인. 개발 DB(ItsmDb)는 API 재시작 시 적용. 브라우저 화면 확인은 안 함.
- 추가(같은 날, 사용자 요청): 새 티켓 작성 화면에서도 첨부 링크를 넣는다(`CreateTicketRequest.Attachments`, `AttachmentLinkForm`/`AttachmentLinkPicker`). 테스트 1건 추가.

## 2026-12-24 — 입력값 검사와 안내 토스트 (완료)

- 문제: 긴 제목(301자)·재오픈 사유(1,001자)·저장된 뷰 이름(201자), 담당자 목록의 null, 5MB 요청 내용이 500. 지연 사유 99는 그대로 저장돼 SLA가 멈춤.
- 서버: `Shared/InputLimits.cs` 기준으로 저장 전에 검사해 400 `{ message }`. enum 숫자 거부, 바디를 읽지 못한 400도 `{ message }`로 통일.
- 프론트: 새 티켓·댓글·재오픈 사유(상세·일괄)에서 보내기 전에 토스트, 90%부터 글자 수 표시.
- 검증: 수정 전 코드에서 새 테스트 11건이 실패함을 확인한 뒤 수정, 테스트 127/127. `tsc -b`·oxlint 오류 없음. 브라우저 화면 확인은 안 함.

## 2026-12-24 — 동시 등록 시 티켓 번호 충돌 수정 (완료)

- 문제: 10건을 동시에 등록하면 8건이 500(같은 번호를 받아 `TicketNumber` 유니크 인덱스 위반).
- 수정: `TicketService.CreateTicketAsync`가 트랜잭션 안에서 앱 잠금(`sp_getapplock`)을 잡고 번호 확인 → 저장. 티켓과 최초 상태 이벤트도 이제 한 트랜잭션으로 저장된다. 스키마 변경 없음.
- 검증: 수정 전 코드에서 20건 동시 등록 테스트가 실패함을 확인한 뒤 수정, 테스트 128/128(Release). 실행 중인 API에 HTTP로 동시 등록하는 확인은 안 함.

## 2026-12-28 — 담당자 지정·해결·재오픈·댓글·멘션 알림 메일 (완료)

- 문제: 메일이 티켓 생성 때만 가서 담당자로 지정되거나 멘션돼도 알 수 없었음.
- 백엔드: `TicketNotificationService`에 `TicketChangedAsync`/`CommentAddedAsync` 추가, 컨트롤러 4개(상세 저장·일괄 상태·일괄 담당자·댓글)에 연결. 메일 모양은 `TicketMailLayout`으로 공용화. 스키마·프론트 변경 없음.
- 검증: 테스트 146/146(Release, 새 테스트 8건 포함). 가짜 대기열로만 확인 — 실제 SMTP 발송과 Outlook 표시는 확인 안 함.

## 2026-12-29 — 제목·분류·담당자 변경 이력을 활동 내역에 표시 (완료)

- 문제: 담당자, 시스템·카테고리, 제목을 바꿔도 활동 내역에 남지 않았음.
- 백엔드: `TicketFieldChange`(마이그레이션 `AddTicketFieldChange`)와 `FieldChangeRecorder` 추가. 상세 저장과 일괄 담당자 지정이 변경과 같은 트랜잭션으로 기록하고, 상세 타임라인에 `Kind="FieldChange"`로 병합.
- 프론트: 활동 내역에 "정보 변경" 탭과 문구(ko/en).
- 검증: 테스트 150건(새 테스트 4건 포함), `tsc -b`·oxlint·vite build 통과. 브라우저 화면 확인은 안 함. 개발 DB는 API 재시작 시 적용.

## 2026-12-29 — 게시판 "내 요청" 탭 (완료)

- 문제: 일반 직원이 자기가 요청한 티켓만 모아 볼 방법이 없었음.
- 목록 조회·내보내기에 `requesterId` 필터 추가, 빠른 뷰 "내 요청"과 저장된 뷰에 연결. 스키마 변경 없음.
- "내 요청" 탭은 종료 티켓도 7일 제한 없이 전부 표시(사용자 결정, `includeAllClosed`).
- 테스트 `tests/Itsm.Api.Tests/Board/RequesterFilterTests.cs`. 브라우저 화면 확인은 안 함.

## 2026-12-30 — SLA·자동 종료에서 주말·공휴일 제외 (완료)

- 문제: SLA가 밤·주말에도 흘러 금요일 저녁에 접수한 72시간 티켓이 월요일 저녁에 초과됐음.
- 하루는 24시간으로 두고 토·일요일, 한국 공휴일(대체공휴일 포함), 관리자가 추가한 휴일을 뺌. 자동 종료 일수와 "SLA 정지 누적"도 같은 달력(`Features/Sla/WorkingCalendar`)으로 셈.
- 한국 공휴일은 코드가 계산(`KoreanHolidays`, 2026~2050년). 2027년 결과를 우주항공청 월력요항의 대체공휴일과 맞춰 봄.
- 관리자 페이지 "휴일" 탭 추가(추가·삭제, 변경 이력), 테이블 `Holidays`(마이그레이션 `AddHoliday`). 개발 DB는 API 재시작 시 적용.
- SLA 테스트의 "N시간 전"을 `WorkingTime.HoursAgo`로 바꿈(주말에 돌리면 결과가 달라지므로).
- 브라우저 화면 확인은 안 함.

## 2026-12-30 — 장애 대응: 파일 로그·상태 확인·DB 재시도·화면 오류 처리 (완료)

- 문제: 로그가 콘솔뿐이고, 상태 확인 주소와 DB 순간 끊김 재시도가 없으며, 화면 오류 하나로 흰 화면이 됐음.
- 구현 내용과 주의점은 `CLAUDE.md` 결정 기록 "장애 대응" 참고. 스키마 변경 없음. DB 백업은 운영 시작 후 정함.
- 직접 트랜잭션을 열던 세 곳(티켓 생성·상세 저장·담당자 추가)을 `DbRetry.InTransactionAsync`로 옮김.
- 검증: 테스트 182건(새 테스트 14건 — DB 세션을 실제로 끊는 경우 포함), `tsc -b`·oxlint·vite build 통과. 일부러 오류를 낸 화면 두 가지(앱 전체, 상세 모달)를 브라우저로 확인.
