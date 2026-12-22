# ITSM

사내 IT 헬프데스크(ITSM) 웹 애플리케이션 리뉴얼. 사용자는 IT팀 상담원 약 100명이고, 요청자는 전 직원(해외 법인 포함)이다.

하나의 ASP.NET Core 프로젝트(`Itsm.Api`) 안에 React 앱(`ClientApp/`)이 들어 있다. 운영 환경에서는 **Kestrel 프로세스 하나**가 API와 화면을 함께 제공한다.

## 주요 기능

- 게시판형 티켓 목록: 필터, Group by, 정렬, 저장된 뷰. 종료 티켓은 기본으로 7일 이내 것만 보임
- 티켓마다 담당자 여러 명(대표 담당자 1명)과 참조자 지정
- 공개 댓글과 내부 메모(그 티켓 담당자끼리만 보임) 구분, @멘션
- 상태 흐름 `Received → Triage → InProgress → Resolved → Closed / Reopened`, Resolved 이후 자동 종료(D-3)
- SLA: 카테고리별 해결 목표 시간. 지연 사유(예: 사용자 답변 대기)가 걸리면 SLA 시간이 멈춤
- 첨부파일, 알림 메일(티켓 생성 시), Excel/CSV 내보내기
- 한국어·영어 화면과 메일. 메일 시각은 받는 사람의 시간대로 표시
- 관리자 페이지: SLA 정책, 시스템·카테고리, 일반 설정, 관리자 지정, 변경 이력

## 기술 스택

### 백엔드 (`src/Itsm.Api`)

| 구분 | 내용 |
|---|---|
| 런타임 | .NET 10 (`net10.0`), ASP.NET Core Web API(컨트롤러 방식) |
| DB | SQL Server, EF Core 10. 개발은 LocalDB(`(localdb)\MSSQLLocalDB`) |
| 인증 | Entra ID SSO(Microsoft.Identity.Web). 로그인(OpenID Connect)은 서버가 하고 브라우저는 HttpOnly 쿠키만 받음(BFF 방식). 개발용 `DevAuth`(고정 사용자 자동 로그인) |
| 외부 연동 | Microsoft Graph(앱 권한): 프로필 사진, 회사 디렉터리 사람 검색 |
| 메일 | MailKit. 사내 SMTP로 보냄. 메모리 대기열 + 백그라운드 발송 + 재시도 |
| 내보내기 | ClosedXML(xlsx), CSV는 직접 구현 |
| API 문서 | OpenAPI + Swagger UI(개발 환경 `/swagger`) |
| 백그라운드 작업 | `IHostedService`: 자동 종료 배치, 메일 발송 |
| 다국어 | `Accept-Language`로 한국어·영어 오류 메시지(`Shared/Localization/Messages.cs`) |
| 테스트 | xUnit, `Microsoft.AspNetCore.Mvc.Testing`(API 통합 테스트) |

설계에서 눈여겨볼 점:

- SLA가 멈춘 시간을 컬럼에 저장하지 않고 상태 이벤트 로그(`TicketStatusEvent`)에서 매번 계산한다.
- 동시 수정 감지: `rowversion` 컬럼 + `If-Match` 헤더. 다르면 409.
- 시각은 UTC로 저장하고, 화면은 브라우저 시간대로, 메일은 받는 사람의 시간대와 언어로 표시한다.

### 프론트엔드 (`src/Itsm.Api/ClientApp`)

| 구분 | 내용 |
|---|---|
| 프레임워크 | React 19 + TypeScript 6 |
| 빌드 | Vite 8. 화면은 브라우저에서만 그림(CSR, 서버 렌더링 없음). 운영 서버에 Node.js 불필요 |
| UI | shadcn/ui(Radix UI) + Tailwind CSS v4 + lucide-react |
| 서버 데이터 | TanStack Query v5(API 캐시, 게시판 30초 폴링) |
| 테이블 | TanStack Table v9(컬럼 그리기 + 행 선택만. 필터·정렬·그룹핑은 서버가 함) |
| 클라이언트 상태 | Redux Toolkit(게시판 조건 `boardSlice` 하나) |
| 라우팅 | React Router 7(상세 모달도 URL `/tickets/:id`로 열림) |
| 다국어 | i18next + react-i18next(문구 키까지 타입 검사) |
| 기타 | sonner(토스트), oxlint(린트) |

## 폴더 구조

```
itsm/
├── itsm.slnx
├── docs/                     요구사항·업무 규칙·디자인 토큰·진행 기록
├── src/Itsm.Api/
│   ├── Features/<기능>/      기능별 Controller + Service + DTO
│   ├── Domain/               엔티티, enum
│   ├── Data/                 AppDbContext, Migrations, SeedData
│   ├── Shared/               인증, 공통 응답, 다국어 메시지
│   ├── ClientApp/            React 앱
│   │   └── src/features/<기능>/   백엔드 Features와 같은 이름(kebab-case)
│   └── Program.cs
└── tests/Itsm.Api.Tests/
```

백엔드 `Features/`와 프론트 `features/`는 기능 단위로 1:1 대응한다(예: `StatusWorkflow` ↔ `status-workflow`).

## 개발 환경

필요한 것: .NET 10 SDK, Node.js(24 이상 권장), SQL Server LocalDB(Visual Studio 설치 시 포함).

API와 프론트를 각각 띄운다:

```bash
# 터미널 1: API (http 5012)
cd src/Itsm.Api
dotnet run --launch-profile Development

# 터미널 2: 프론트 (http://localhost:5173)
cd src/Itsm.Api/ClientApp
npm install
npm run dev
```

- 브라우저로는 `http://localhost:5173`에 접속한다. Vite가 `/api` 요청을 5012로 넘겨 준다.
- API는 반드시 `Development` 프로파일(http 전용)로 띄운다. "Development HTTPS" 프로파일로 띄우면 https로 리다이렉트되면서 Vite 프록시를 거치지 않게 된다. Visual Studio에서도 시작 프로파일을 "Development"로 맞출 것.
- 개발 환경에서는 API를 시작할 때 마이그레이션 적용과 시드 데이터 삽입이 자동으로 된다.
- 개발용 인증(`appsettings.Development.json`의 `DevAuth`)이 켜져 있으면 모든 요청이 `DevAuth:UserEmail` 사용자로 로그인된다.

### 비밀 값

비밀 값은 저장소에 넣지 않는다. 개발 PC에서는 user-secrets, 운영에서는 환경 변수(`__` 구분)로 넣는다.

```bash
cd src/Itsm.Api
dotnet user-secrets set "AzureAd:ClientSecret" "<값>"   # Entra 로그인, Graph(사진·사람 검색)
dotnet user-secrets set "Smtp:Host" "<값>"               # 알림 메일
dotnet user-secrets set "Smtp:UserName" "<값>"
dotnet user-secrets set "Smtp:Password" "<값>"
dotnet user-secrets set "Smtp:FromAddress" "<값>"
```

개발 중 메일을 켤 때는 `Notifications:Email:RedirectTo`를 반드시 설정한다. 그래야 모든 메일이 실제 받는 사람 대신 그 주소로만 간다.

## 테스트

```bash
dotnet test itsm.slnx
```

일부 테스트는 LocalDB에 실행할 때마다 임시 DB(`ItsmTests_xxx`)를 만든다.

## 빌드·배포

```bash
dotnet publish src/Itsm.Api -c Release -o <출력 폴더>
```

- Release publish 때만 `ClientApp`에서 `npm install` → `npm run build`가 돌고, 결과물이 출력 폴더의 `wwwroot/`에 들어간다. `dotnet build`/`dotnet run`에서는 npm이 돌지 않는다.
- 운영 서버에는 .NET 런타임만 있으면 된다(Node.js 불필요).
- 운영에서는 시작 시 마이그레이션을 하지 않는다. 배포할 때 따로 적용한다.
- 배포 전 확인할 것:
  - `ConnectionStrings`를 운영 DB로 바꾼다. 기본 `appsettings.json`에는 LocalDB 값이 들어 있다.
  - `Admin:BootstrapEmails`에 첫 관리자 이메일을 넣는다.
  - `AzureAd`·`Smtp` 비밀 값은 환경 변수로 넣는다.
  - 첨부파일 폴더(`Attachments:RootPath`)를 백업 대상에 넣는다. DB 백업에는 포함되지 않는다.

## 문서

| 문서 | 내용 |
|---|---|
| `CLAUDE.md` | 결정 기록, API 라우트, 설계 의도(가장 최신 기준) |
| `docs/systemRule.md` | 업무 규칙: 상태 전이, SLA, 권한, 첨부 제한, 내보내기 컬럼 |
| `docs/scaffold-request.md` | 최초 요구사항·설계 스펙 |
| `docs/design-tokens.md` | 프론트 색상 토큰 |
| `docs/progress-log.md` | 단계별 진행 내역 |
| `I18N_GUIDE.md` | 다국어 작업 방법 |
| `PROJECT_SUMMARY.md` | 프로젝트 요약, 백엔드·프론트 기능 대응표 |

## 지금 범위에 없는 것

SignalR 실시간 갱신, Azure Blob(첨부는 지금 서버 로컬 폴더에 저장), 모바일·외부 앱용 Bearer 토큰 인증. Teams 알림과 Power BI 직접 연동은 하지 않기로 했다(알림은 메일, Power BI는 내보낸 파일을 가져와서 씀).
