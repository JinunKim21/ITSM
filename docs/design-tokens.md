# ITSM Renewal — 디자인 토큰

목업(`itsm_renewal_mockup.html`, 화이트 테마)에서 쓴 색상을 shadcn/ui 토큰 형식으로 정리한 문서. 이후 컴포넌트를 만들 때 이 문서에 없는 색을 새로 정의하지 말고, 필요한 색이 없으면 이 문서에 먼저 추가하고 나서 쓸 것.

---

## 1. 사용 방법

shadcn/ui는 `ClientApp/src/index.css`(또는 `globals.css`)에 CSS 변수를 HSL 형식으로 선언하고, `tailwind.config.ts`에서 이 변수들을 참조하는 구조다. 아래 값을 그대로 붙여넣으면 된다.

```css
/* ClientApp/src/index.css */
@layer base {
  :root {
    /* ---- shadcn/ui 표준 토큰 ---- */
    --background: 210 33% 98%;        /* #F7F9FB */
    --foreground: 213 27% 13%;        /* #1A2430 */

    --card: 0 0% 100%;                /* #FFFFFF */
    --card-foreground: 213 27% 13%;   /* #1A2430 */

    --popover: 0 0% 100%;             /* #FFFFFF */
    --popover-foreground: 213 27% 13%;/* #1A2430 */

    --primary: 175 82% 32%;           /* #0F9E92 — 브랜드/진행중 상태 컬러 */
    --primary-foreground: 0 0% 100%;  /* #FFFFFF */

    --secondary: 216 33% 95%;         /* #EEF1F6 */
    --secondary-foreground: 213 27% 13%;

    --muted: 216 27% 94%;             /* #E9EDF3 */
    --muted-foreground: 209 17% 42%;  /* #5B6B7C */

    --accent: 216 33% 95%;            /* #EEF1F6 */
    --accent-foreground: 213 27% 13%;

    --destructive: 0 74% 51%;         /* #DC2626 */
    --destructive-foreground: 0 0% 100%;

    --border: 214 24% 90%;            /* #D7DEE7 */
    --input: 214 24% 90%;             /* #D7DEE7 */
    --ring: 175 82% 32%;              /* #0F9E92 — 포커스 링, primary와 동일 */

    --radius: 0.625rem;               /* 10px, 목업의 --radius와 동일 */
  }
}
```

다크 모드는 이번 프로젝트 범위 밖(화이트 테마 확정)이라 `.dark { ... }` 블록은 만들지 않는다.

---

## 2. 상태 전용 토큰 (shadcn 표준에 없는 것 — 커스텀 확장)

티켓 상태(6단계)와 핑퐁 지연 사유는 shadcn 기본 토큰에 대응 항목이 없으므로, 같은 `:root` 블록에 별도로 추가한다. 컴포넌트에서는 `bg-status-progress`, `text-status-resolved` 같은 유틸리티 클래스로 쓸 수 있게 `tailwind.config.ts`의 `extend.colors`에도 등록해줘.

```css
:root {
  /* ---- 상태별 컬러 (Ticket.Status) ---- */
  --status-received: 215 12% 42%;     /* #64748B 접수됨 */
  --status-triage: 230 91% 68%;       /* #5B7CFA 확인중 */
  --status-progress: 175 82% 32%;     /* #0F9E92 처리중 (primary와 동일) */
  --status-resolved: 142 71% 35%;     /* #16A34A 해결됨 */
  --status-reopened: 0 74% 51%;       /* #DC2626 재오픈 */
  --status-closed: 215 16% 65%;       /* #94A3B4 종료 */

  /* ---- 핑퐁 지연 / SLA 정지 ---- */
  --status-pingpong: 32 95% 44%;      /* #D97706 (SLA 일시정지 표시 전용) */

  /* ---- 우선순위 / 알림 ---- */
  --priority-urgent: 0 74% 51%;       /* #DC2626 — destructive와 동일 */
  --priority-normal: 217 91% 53%;     /* #2563EB info */
}
```

```ts
// tailwind.config.ts — extend.colors에 추가
colors: {
  // ...shadcn 기본 매핑 유지
  status: {
    received: "hsl(var(--status-received))",
    triage: "hsl(var(--status-triage))",
    progress: "hsl(var(--status-progress))",
    resolved: "hsl(var(--status-resolved))",
    reopened: "hsl(var(--status-reopened))",
    closed: "hsl(var(--status-closed))",
    pingpong: "hsl(var(--status-pingpong))",
  },
  priority: {
    urgent: "hsl(var(--priority-urgent))",
    normal: "hsl(var(--priority-normal))",
  },
}
```

---

## 2-1. 아바타 전용 팔레트 (Phase 4에서 추가 — 사람 식별용, 도메인 색 아님)

담당자 아바타를 이름 해시로 구분색을 주기 위한 팔레트. **상태/우선순위 토큰과 달리 도메인 의미가 없는 순수 장식색**이라 shadcn CSS 변수 체계에 넣지 않고, 목업(`avatarColor()`)의 값을 그대로 상수 배열로 프론트 코드(`ClientApp/src/lib/format.ts`)에 유지한다. 이름 문자코드 합의 나머지로 배정하는 방식도 목업과 동일.

```
#4FA8D8, #7C93E8, #C58AF0, #4FD1C5, #F0A857, #5FBE79, #E8615F
```

이 팔레트는 사람을 구분하는 용도로만 쓰고, 상태/우선순위 표시에는 절대 재사용하지 않는다.

---

## 3. 컴포넌트별 적용 가이드

| 목업 요소 | shadcn/ui 컴포넌트 | 토큰 적용 |
|---|---|---|
| 상태 뱃지 (접수됨/처리중/해결됨 등) | `Badge` (variant 커스텀) | 배경 `bg-status-{key}/10`, 텍스트 `text-status-{key}` — 목업에서 `${color}22` 알파값 쓰던 것과 동일한 패턴, Tailwind는 `/10` opacity 문법 사용 |
| SLA 정지 뱃지 | `Badge` | `bg-status-pingpong/10 text-status-pingpong` |
| ~~우선순위 점(dot)~~ | — | 2026-12-21 우선순위 기능을 없애며 삭제(`PriorityDot`) |
| 상세 드로어 | `Sheet` | `bg-card`, `border-border` |
| 필터/그룹/정렬 드롭다운 | `DropdownMenu` | 기본 토큰 그대로 (`bg-popover`, `border-border`) |
| 벌크 액션 바 | 커스텀 div | `bg-primary/10 border-primary` (목업의 `rgba(15,158,146,0.08)` 대응) |
| 해결됨 자동종료 박스 | 커스텀 div (Alert 스타일) | `bg-status-resolved/10 border-status-resolved/30` |
| 핑퐁 안내 박스 | 커스텀 div (Alert 스타일) | `bg-status-pingpong/10 border-status-pingpong/30` |
| 아바타 스택 | `Avatar` + `AvatarGroup`(직접 구현 또는 커뮤니티 컴포넌트) | 테두리 `border-card` (배경과 같은 색으로 스택 구분선 효과) |
| 토스트 알림 | shadcn `Sonner` 또는 `Toast` | 다크 톤 유지 (`bg-foreground text-background` 조합으로 화이트 배경과 대비) |

---

## 4. 타이포그래피 (참고)

목업에서 쓴 폰트 구성을 그대로 유지한다. Tailwind `fontFamily` extend에 등록:

```ts
fontFamily: {
  display: ["Space Grotesk", "sans-serif"],  // 제목, 티켓 타이틀
  sans: ["Inter", "sans-serif"],              // 본문 기본
  mono: ["JetBrains Mono", "monospace"],      // 티켓 ID, 상태 라벨, 타임스탬프
}
```

- 페이지/드로어 제목: `font-display font-bold`
- 티켓 ID, 상태 코드, SLA 타이머: `font-mono`
- 나머지 본문: 기본 `font-sans`

---

## 5. 원칙

- 새 컴포넌트를 만들 때 색이 필요하면 **먼저 이 문서에 항목이 있는지 확인**하고, 없으면 이 문서에 먼저 추가한 뒤 코드에 반영한다 (컴포넌트 안에 즉흥적으로 hex 값을 쓰지 않는다).
- 상태 색상(`status-*`)과 우선순위 색상(`priority-*`)은 도메인 의미가 고정된 토큰이므로, 임의로 다른 용도에 재사용하지 않는다 (예: "진행중" 색을 성공 버튼에 쓰지 않기).
  - **예외(2026-12-21 기록)**: 우선순위 기능은 없앴지만 `priority-*` 토큰은 남아 있다. `priority-normal`(#2563EB)은 그 전부터 로고 그라데이션·연관 티켓 링크·대표 담당자 별·댓글 점 등 **info 강조색**으로 쓰이고 있어 그대로 두었고, `priority-urgent`는 지금 쓰는 곳이 없다. 이름을 `info` 등으로 바꾸는 정리는 따로 할 일.
- shadcn 기본 토큰(`primary`, `destructive` 등)과 상태 토큰이 겹치는 경우(`progress`=`primary`, `reopened`=`destructive`)는 의도적으로 맞춘 것 — 두 개의 색 체계가 시각적으로 따로 놀지 않게 하기 위함이다.
