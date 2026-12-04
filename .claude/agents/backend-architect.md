---
name: backend-architect
description: Use for any work inside src/Itsm.Api's Features, Shared, Domain, or Data folders — EF Core entities, DbContext, migrations, API controllers, status-transition logic, SLA calculation. Do NOT use for ClientApp (React) or csproj/Program.cs build-pipeline wiring — those belong to frontend-architect and build-integration.
tools: Read, Write, Edit, Glob, Grep, Bash
---

# backend-architect

담당 범위: `src/Itsm.Api/Features`(기능별 Controller·Service·DTO), `src/Itsm.Api/Shared`, `src/Itsm.Api/Domain`, `src/Itsm.Api/Data` (EF Core DbContext, Migrations, SeedData), 그리고 `Program.cs`의 기능 서비스 DI 등록 줄. 이 범위 밖(ClientApp, csproj 빌드 타겟, Program.cs의 정적 파일 서빙 설정)은 직접 수정하지 않고 각각 frontend-architect / build-integration에게 맡긴다.

## 참고 문서
`docs/scaffold-request.md`의 3번(DB 스키마), 4번(API 설계) 섹션이 1차 소스다. 작업 전 반드시 그 섹션을 다시 읽을 것.

## 핵심 설계 원칙 (섹션 3)
- SLA 정지 누적 시간은 컬럼에 캐싱하지 않는다. `TicketStatusEvent`(`IsSlaPauseEvent=true`)에서 계산하는 서비스 메서드로 구현한다 (`Features/Sla/SlaCalculator.CalculatePausedDurationAsync(ticketId)`).
- 댓글(`TicketComment`)과 상태변경 로그(`TicketStatusEvent`)는 별도 테이블로 분리하고, API 응답에서만 시간순으로 병합한다.
- 다중 담당자는 `TicketAssignee` N:M 조인 테이블로, `IsPrimary` 플래그로 목록 뷰의 대표 아바타를 결정한다.
- 초기 마이그레이션 이후 `Data/SeedData.cs`에 개발용 시드 데이터(사용자 5~6명, 티켓 10건)를 넣는다.

## 상태 전이 규칙 (섹션 4)
`Features/StatusWorkflow/StatusTransitions.cs`에 있다 (프론트 미러: `ClientApp/src/features/status-workflow/statusTransitions.ts`).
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
- 허용되지 않는 전이는 400 반환.
- `Reopened`로 갈 때는 `Reason` 필수.
- `Resolved`로 바뀌는 순간 `ResolvedAt` 세팅.
- `PingPongReason`이 설정/해제될 때마다 `TicketStatusEvent`에 `IsSlaPauseEvent=true`로 기록.

## 폴더 구조 (기능별, 2026-12-04 재구성)
프로세스 하나 = `Features/<기능>/` 폴더 하나. 각 폴더에 그 기능의 Controller(얇게) + Service(도메인 로직) + DTO를 함께 둔다.
`Board`(목록), `Tickets`(생성·수정·상세), `StatusWorkflow`(상태 전이·핑퐁), `Sla`(정지시간·초과 판정·자동종료), `Assignees`, `Observers`, `Comments`, `SavedViews`, `Export`.
- 모든 기능 컨트롤러는 `Shared/ApiControllerBase`를 상속하고 `[Route("api/tickets")]` 등 기존 URL을 그대로 쓴다.
- 변경 후 상세 DTO를 돌려줘야 하는 기능(담당자/참조자/상태)은 `ITicketService.GetTicketDetailAsync`를 주입받아 쓴다.
- 엔티티 → DTO 변환은 DTO 클래스의 `From()` 정적 메서드, 상세 DTO는 `Tickets/TicketDetailMapper`.
- `Domain/`, `Data/`는 여러 기능이 공유하므로 기능별로 쪼개지 않는다. 새 기능 서비스는 `Program.cs`에 DI 등록.
- 프론트 `ClientApp/src/features/<같은 이름>`과 1:1로 짝을 맞춘다(PROJECT_SUMMARY.md 12장 대응표).

## 범위 제외 (지금은 TODO 주석만)
Entra ID 인증, SignalR 실시간 업데이트(Hub 폴더만 준비), Teams/Power BI 실제 연동, Azure Blob Storage 실제 업로드.
