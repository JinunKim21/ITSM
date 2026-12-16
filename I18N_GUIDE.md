# 다국어(i18n) 적용 과정 정리

ITSM 화면에 한국어·영어를 붙인 과정을 순서대로 정리한 문서입니다(2026-12-15, 1단계: 화면 문구).
처음부터 따라 하면 같은 구조를 다른 프로젝트에도 만들 수 있도록 **무엇을 왜 썼는지 → 어떤 순서로 만들었는지 → 기존 코드를 어떻게 바꿨는지 → 어떻게 검증했는지** 순서로 적었습니다.

---

## 0. 한눈에 보기

```
사용자가 화면을 연다
   │
   ├─ shared/i18n/index.ts      언어 결정: 서버 저장값 → 이 PC 저장값 → 브라우저 언어
   │                            → i18next 초기화, <html lang> 맞춤
   │
   ├─ 컴포넌트                   t("board.empty") → 현재 언어 문구
   │                            (문구는 locales/ko.ts, locales/en.ts)
   │
   ├─ 헤더 이름 메뉴 → "언어"      setLanguage("en") + 서버에 저장(PUT /api/me/locale)
   │        │
   │        └─ LanguageRoot      언어가 바뀌면 앱 전체를 다시 그림
   │
   └─ 모든 API 요청               Accept-Language: ko|en 헤더 → 서버 오류 메시지·관리자 설정 문구가 이 언어로
```

| 단계 | 내용 | 상태 |
|---|---|---|
| 1단계 | 화면(React)에 박혀 있던 한국어 문구 → 번역 파일로 | 완료 |
| 2단계 | 서버가 만드는 문구(오류 메시지, 관리자 설정 이름·설명) | 완료 (2026-12-16) |
| 3단계 | 알림 메일을 받는 사람 언어로 | 완료 (2026-12-16) |

---

## 1. 사용한 도구와 목적

| 도구 | 목적 | 비고 |
|---|---|---|
| **i18next** | 번역의 핵심 엔진. 키(`"board.empty"`)를 현재 언어의 문구로 바꿔 주고, `{{count}}` 같은 값 끼우기와 단수/복수 처리를 한다 | React와 무관한 순수 JS 라이브러리 |
| **react-i18next** | i18next를 React에 연결. `<Trans>` 컴포넌트(문구 안에 `<b>` 같은 태그 넣기)와 `useTranslation` 훅(언어 변경 감지)을 제공 | |
| **TypeScript 타입 선언** (`i18next.d.ts`) | `t("...")`의 키를 컴파일 시점에 검사. 없는 키를 쓰면 빨간 줄 + 빌드 실패 | 별도 패키지 없음 |
| **Intl API** (브라우저 내장) | 날짜·숫자·상대 시간 형식(`3시간 전` / `3 hours ago`). 이미 `shared/lib/format.ts`에서 쓰고 있었고, `<html lang>`만 바꿔 주면 따라온다 | 번역 파일에 날짜 형식을 넣지 않는다 |
| **ASP.NET Core + EF Core** | 사용자가 고른 언어를 계정(DB)에 저장 → 다른 PC, 알림 메일에서도 사용 | `User.Locale` 컬럼 |

설치:
```bash
cd src/Itsm.Api/ClientApp
npm i i18next react-i18next
```

### 왜 이 방식을 골랐나
- **i18next**: React 생태계에서 가장 널리 쓰이고, 단수/복수·값 끼우기·타입 검사를 다 지원한다.
- **번역 파일을 JSON이 아니라 TS 객체로**: 두 언어의 키 구조가 같은지 TypeScript가 검사해 준다. JSON이면 키가 빠져도 런타임에야 알 수 있다.
- **훅 없이 `t()`만 쓰는 구조**: 66개 파일을 바꿔야 해서, 파일마다 `const { t } = useTranslation()`을 넣는 대신 `import { t }` 한 줄로 끝나게 했다. 대신 언어가 바뀌면 앱 전체를 다시 그린다(아래 3-4 참고).

---

## 2. 파일을 만든 순서

아래 순서대로 만들면 중간중간 `npx tsc -b`로 확인하면서 진행할 수 있다.

```
ClientApp/src/shared/i18n/
├── locales/types.ts      ① 두 언어 파일의 "모양"을 맞추는 타입
├── locales/en.ts         ② 영어 문구 (키의 기준)
├── locales/ko.ts         ③ 한국어 문구 (en과 같은 키를 강제)
├── i18next.d.ts          ④ t()의 키 타입 검사 연결
├── index.ts              ⑤ i18next 초기화, 언어 결정, t / setLanguage 내보내기
└── LanguageRoot.tsx      ⑥ 언어가 바뀌면 앱 전체를 다시 그리는 컴포넌트

ClientApp/src/main.tsx    ⑦ 초기화 import + LanguageRoot로 감싸기
ClientApp/src/shared/lib/enumMeta.ts   ⑧ labelRecord(getter) — 상수 라벨 처리
ClientApp/src/shared/api/client.ts     ⑨ Accept-Language 헤더
(기존 화면 파일들)          ⑩ 한국어 문구 → t() 로 교체 (기능별로)
백엔드 User.Locale + API   ⑪ 언어를 계정에 저장
features/me/api.ts         ⑫ 서버 저장값과 동기화 + 언어 변경 훅
features/board/AppHeader   ⑬ 언어 선택 메뉴
```

### ① `locales/types.ts` — 두 언어 파일의 모양 맞추기

영어는 단수/복수가 있어서 `total_one`, `total_other` 두 키가 필요하고, 한국어는 `total_other` 하나면 된다. 그래서 **영어를 기준**으로 삼고 "한국어는 같은 키를 모두 가져야 하되 `_one`은 없어도 된다"는 타입을 만든다.

```ts
type IsPluralOne<K> = K extends `${string}_one` ? true : false

export type LocaleShape<T> = {
  [K in keyof T as IsPluralOne<K> extends true ? never : K]: T[K] extends string ? string : LocaleShape<T[K]>
} & {
  [K in keyof T as IsPluralOne<K> extends true ? K : never]?: string
}
```

### ② `locales/en.ts` — 영어 문구 (키의 기준)

기능별로 섹션을 나눈다(`common`, `enums`, `header`, `board`, `ticket`, `status`, `comments`, `admin` …). 백엔드·프론트 기능 폴더 이름과 맞추면 찾기 쉽다.

```ts
export const en = {
  common: {
    cancel: "Cancel",
    save: "Save",
    loading: "Loading...",
  },
  enums: {
    status: { Received: "Received", InProgress: "In progress", /* ... */ },
  },
  board: {
    empty: "No tickets match these filters.",
    total_one: "<b>{{count}}</b> ticket",      // 단수
    total_other: "<b>{{count}}</b> tickets",   // 복수
  },
}
```

규칙:
- 값 끼우기: `{{name}}` → `t("key", { name: "홍길동" })`
- 단수/복수: `xxx_one` / `xxx_other` → `t("xxx", { count: 3 })` (i18next가 count를 보고 고름)
- 강조 등 태그: 문구 안에 `<b>...</b>` → 화면에서 `<Trans>`로 그림(아래 3-3)

### ③ `locales/ko.ts` — 한국어 문구

```ts
import type { en } from "./en"
import type { LocaleShape } from "./types"

export const ko: LocaleShape<typeof en> = {
  common: { cancel: "취소", save: "저장", loading: "불러오는 중..." },
  enums: { status: { Received: "접수됨", InProgress: "처리중", /* ... */ } },
  board: {
    empty: "조건에 맞는 티켓이 없어요.",
    total_other: "총 <b>{{count}}</b>건",   // 한국어는 _other만
  },
}
```

`LocaleShape<typeof en>` 덕분에 영어에 있는 키가 한국어에 없으면 **컴파일 에러**가 난다.

### ④ `i18next.d.ts` — t()의 키 검사

```ts
import "i18next"
import type { en } from "./locales/en"

declare module "i18next" {
  interface CustomTypeOptions {
    defaultNS: "translation"
    resources: { translation: typeof en }
  }
}
```

이후 `t("board.nope")`처럼 없는 키를 쓰면 `tsc`가 에러를 낸다(실제로 확인함).

### ⑤ `index.ts` — 초기화와 언어 결정

핵심만 발췌:

```ts
import i18n from "i18next"
import { initReactI18next } from "react-i18next"
import { en } from "./locales/en"
import { ko } from "./locales/ko"

export const SUPPORTED_LANGUAGES = ["ko", "en"] as const
export type Language = (typeof SUPPORTED_LANGUAGES)[number]
export const LANGUAGE_NAMES: Record<Language, string> = { ko: "한국어", en: "English" }

const STORAGE_KEY = "itsm.language"

function detectLanguage(): Language {
  const stored = localStorage.getItem(STORAGE_KEY)          // 1) 이 PC에서 고른 적 있으면
  if (isLanguage(stored)) return stored
  const browser = navigator.languages ?? [navigator.language] // 2) 브라우저 언어
  return browser.some((l) => l?.toLowerCase().startsWith("ko")) ? "ko" : "en"
}

void i18n.use(initReactI18next).init({
  resources: { ko: { translation: ko }, en: { translation: en } },
  lng: detectLanguage(),
  fallbackLng: "ko",
  interpolation: { escapeValue: false }, // React가 이미 이스케이프하므로 끔
})

// <html lang>을 언어와 맞춘다 → Intl 날짜·숫자 형식(format.ts)이 따라온다
const applyHtmlLang = (lng: string) => (document.documentElement.lang = lng)
applyHtmlLang(i18n.language)
i18n.on("languageChanged", applyHtmlLang)

export function setLanguage(lng: Language) {
  localStorage.setItem(STORAGE_KEY, lng)
  if (i18n.language !== lng) void i18n.changeLanguage(lng)
}

export const t = i18n.t.bind(i18n)   // 어디서든 import { t } 로 사용
```

> 서버에 저장된 언어(3순위가 아니라 **1순위**)는 로그인 정보를 받아온 뒤에 적용한다 → ⑫

### ⑥ `LanguageRoot.tsx` — 언어가 바뀌면 다시 그리기

```tsx
export function LanguageRoot({ children }: { children: ReactNode }) {
  const { i18n } = useTranslation()      // 언어 변경을 감지하는 건 여기 한 곳뿐
  return <div key={i18n.language} className="contents">{children}</div>
}
```

`key`가 바뀌면 React가 안쪽을 통째로 새로 만든다 → 모든 컴포넌트가 다시 `t()`를 불러 새 언어로 그려진다.
- 유지되는 것: URL, 서버 데이터 캐시(TanStack Query), Redux(게시판 필터 등) — 모두 바깥에 있으므로
- 초기화되는 것: 입력 중이던 내용(언어를 바꾸는 일은 드물어서 허용)

`className="contents"`는 감싸는 div가 레이아웃에 영향을 주지 않게 한다.

### ⑦ `main.tsx` — 연결

```tsx
import "@/shared/i18n"                              // 초기화(언어 결정)
import { LanguageRoot } from "@/shared/i18n/LanguageRoot"

createRoot(...).render(
  <Provider store={store}>
    <QueryClientProvider client={queryClient}>
      <LanguageRoot>                                 {/* 확인창(ConfirmProvider)·토스트까지 감싸야 함 */}
        <TooltipProvider>
          <ConfirmProvider>
            <BrowserRouter><App /></BrowserRouter>
          </ConfirmProvider>
          <Toaster />
        </TooltipProvider>
      </LanguageRoot>
    </QueryClientProvider>
  </Provider>,
)
```

> 처음엔 LanguageRoot를 `<App />` 바로 바깥에 뒀는데, 그러면 그보다 바깥의 `ConfirmProvider`(확인창의 "취소/확인" 버튼)가 언어를 바꿔도 다시 그려지지 않는다. 그래서 Redux·Query 캐시 바로 안쪽으로 옮겼다.

---

## 3. 기존 코드를 바꾼 방법 (패턴별)

### 3-1. 기본: 문자열 → `t()`

```tsx
// 전
<p>조건에 맞는 티켓이 없어요.</p>
toast.success(`${detail.ticketNumber} 티켓이 생성됐어요.`)
placeholder="티켓 검색 (ID, 제목, 요청자)"

// 후
import { t } from "@/shared/i18n"
<p>{t("board.empty")}</p>
toast.success(t("ticket.new.created", { number: detail.ticketNumber }))
placeholder={t("board.toolbar.searchPlaceholder")}
```

### 3-2. 숫자에 따라 달라지는 문구: `count`

```tsx
// 전:  {group.count}건
// 후:
{t("board.groupCount", { count: group.count })}
// en: groupCount_one "{{count}} ticket" / groupCount_other "{{count}} tickets"
// ko: groupCount_other "{{count}}건"
```

### 3-3. 문구 안에 굵게(태그)가 있을 때: `<Trans>`

```tsx
// 전
총 <span className="font-mono font-semibold">{data.totalCount}</span>건

// 후  (문구: ko "총 <b>{{count}}</b>건", en "<b>{{count}}</b> tickets")
import { Trans } from "react-i18next"
<Trans
  i18nKey="board.total"
  count={data.totalCount}
  components={{ b: <span className="font-mono font-semibold" /> }}
/>
```

문구 속 `<b>`가 `components.b`로 바뀐다. 어순이 언어마다 달라도(한국어 "총 N건" / 영어 "N tickets") 문구 파일만 다르게 쓰면 된다.

### 3-4. ⚠️ 모듈 최상단 상수 — 가장 주의할 점

```ts
// ❌ 이렇게 하면 처음 언어로 굳는다 (파일을 처음 읽을 때 한 번만 실행되므로)
const QUICK_VIEWS = [{ id: "all", label: t("savedViews.quick.all") }]
```

해결 방법 두 가지:

**(a) 키만 두고 그릴 때 번역** — 대부분 이 방법을 썼다.
```tsx
const QUICK_VIEWS: QuickView[] = ["all", "mine", "observing", "pingpong", "overdue"]
...
{QUICK_VIEWS.map((v) => <div key={v}>{t(`savedViews.quick.${v}`)}</div>)}
```
템플릿 문자열 키도 `v`의 타입이 정해져 있으면 타입 검사가 된다.

**(b) getter — 기존 사용처를 그대로 두고 싶을 때** (`shared/lib/enumMeta.ts`)

`STATUS_META[s].label`, `TYPE_META[t]` 같은 코드가 수십 곳에 있어서 사용처를 고치지 않으려고, "읽는 순간에 번역하는" 객체로 바꿨다.

```ts
// 객체 안의 속성 하나 → get
Received: {
  get label() { return t("enums.status.Received") },
  badgeClass: "...",
},

// Record 전체 → labelRecord 헬퍼
export function labelRecord<K extends string>(keys: readonly K[], label: (key: K) => string) {
  const record = {} as Record<K, string>
  for (const key of keys) Object.defineProperty(record, key, { get: () => label(key), enumerable: true })
  return record
}

export const TYPE_META = labelRecord<TicketType>(["Hardware", "Account", "Software", "Network"],
  (k) => t(`enums.type.${k}`))
```

같은 방식으로 `board/labels.ts`(Group by/Sort 라벨), `admin/ChangeLogPanel.tsx`(이력 구분·필드명)도 바꿨다.

테이블 컬럼 정의처럼 모듈 상수 안의 문자열은 함수로:
```ts
header: "제목"          →   header: () => t("board.columns.title")
```

### 3-5. 서버가 주는 값을 화면에서 번역 (게시판 그룹 머리글)

서버는 그룹 key(`InProgress`, `Urgent`, `unassigned` …)와 한국어 label을 준다. key가 우리가 아는 값이면 화면에서 번역하고, 아니면(담당자 이름) 서버 label을 그대로 쓴다.

```ts
export function groupLabel(key: string, serverLabel: string): string {
  for (const prefix of ["enums.status", "enums.priority", "enums.type", "enums.group"]) {
    const id = `${prefix}.${key}`
    if (i18n.exists(id)) return i18n.t(id as never)
  }
  return serverLabel
}
```

### 3-6. "1시간 미만"처럼 Intl로 못 만드는 문구

날짜·숫자 형식은 Intl이 언어별로 만들어 주지만, "미만" 같은 말은 못 만든다 → 번역 파일로(`common.lessThanHour`).

### 3-7. 자주 쓰는 답변(매크로) 같은 "입력값의 재료"

댓글 입력창에 넣는 자주 쓰는 답변도 화면 언어를 따르게 키로 바꿨다(`comments.macros.*`). 한번 입력창에 들어간 뒤엔 사용자 입력이라 번역하지 않는다.

### 번역하지 않은 것
- 사람이 입력한 내용(티켓 제목·본문·댓글), 사람 이름·부서
- mock 데이터(`mockTickets.ts`, `mockUsers.ts`)
- 코드 주석
- 서버가 보내는 오류 메시지 → 2단계

---

## 4. 언어를 계정에 저장하기 (백엔드 + 동기화)

### ⑪ 백엔드
1. `Domain/User.cs`에 `public string? Locale { get; set; }` 추가
2. `Data/AppDbContext.cs`에 `entity.Property(u => u.Locale).HasMaxLength(10);`
3. 마이그레이션
   ```bash
   cd src/Itsm.Api
   dotnet ef migrations add AddUserLocale -o Data/Migrations
   ```
   > API가 실행 중이면 `bin/Debug`가 잠겨 빌드가 실패한다. 그럴 땐 `--configuration EfTool`처럼 다른 빌드 구성을 주면 다른 폴더(`bin/EfTool`, gitignore됨)에 빌드해서 만들 수 있다.
4. `Shared/SupportedLocales.cs` — 지원 언어 목록(`ko`, `en`). 프론트 `SUPPORTED_LANGUAGES`와 맞출 것
5. `Features/Me/MeController.cs`
   - `GET /api/me` 응답에 `locale`
   - `PUT /api/me/locale { locale: "en" }` — 지원하지 않는 값이면 400

### ⑫ `features/me/api.ts` — 동기화

```ts
// 화면을 열 때(App.tsx에서 호출): 서버에 저장된 언어가 있으면 그걸로, 없으면 지금 언어를 저장
export function useSyncMyLanguage() {
  const me = useMeQuery().data
  useEffect(() => {
    if (!me) return
    if (isLanguage(me.locale)) {
      if (me.locale !== getLanguage()) setLanguage(me.locale)
      return
    }
    void updateMyLocale(getLanguage())   // 처음 접속 → 알림 메일 언어용으로 저장
  }, [me])
}

// 사용자가 메뉴에서 고를 때
export function useChangeLanguage() {
  const queryClient = useQueryClient()
  return (lng: Language) => {
    // 캐시부터 바꿔야 다시 그려진 뒤 useSyncMyLanguage가 예전 언어로 되돌리지 않는다
    queryClient.setQueryData<MeDto>(meKeys.me, (old) => old && { ...old, locale: lng })
    setLanguage(lng)
    void updateMyLocale(lng)
  }
}
```

최종 언어 결정 순서: **서버 `User.Locale` → 이 PC localStorage → 브라우저 언어**

### ⑬ 언어 선택 메뉴 (`AppHeader.tsx`)

헤더 이름 드롭다운에 `DropdownMenuRadioGroup`으로 `SUPPORTED_LANGUAGES`를 나열. 언어 이름은 그 언어 자신의 이름(`한국어`, `English`)으로 둔다 — 모르는 언어 화면에서도 찾을 수 있게.

### ⑨ `client.ts` — Accept-Language

```ts
headers: {
  "Accept-Language": getLanguage(),   // 2단계에서 서버가 이 언어로 오류 메시지를 만든다
  ...
}
```

---

## 5. 작업하면서 만난 함정

| 문제 | 원인 | 해결 |
|---|---|---|
| 언어를 바꿔도 일부 문구가 그대로 | 모듈 최상단 상수에 `t()` 결과를 담음 | 키만 두고 렌더 때 번역, 또는 getter(`labelRecord`) |
| 확인창 "취소/확인"만 안 바뀜 | `ConfirmProvider`가 `LanguageRoot` 바깥 | `LanguageRoot`를 더 바깥으로 |
| 스크립트로 문자열 바꾸기가 일부 실패 | 파일마다 줄바꿈이 CRLF/LF 섞임 | 고칠 파일을 먼저 LF로 통일(`sed -i 's/\r$//'`). git이 `autocrlf`로 정규화하므로 줄바꿈만 바뀐 건 커밋에 안 남는다 |
| 컴포넌트 안 `const t = row.original` | 지역 변수 `t`가 번역 함수 `t`를 가림 | 지역 변수를 `ticket` 등으로 이름 변경 |
| oxlint 경고 "Fast refresh only works…" | `main.tsx` 안에 컴포넌트 정의 | `LanguageRoot`를 별도 파일로 |
| 단수/복수 키 개수가 언어마다 다름 | 영어 `_one`/`_other`, 한국어 `_other`만 | 영어를 키 기준으로 + `LocaleShape` 타입 |

---

## 6. 검증한 방법

```bash
cd src/Itsm.Api/ClientApp
npx tsc -b            # 타입 검사 — 키 누락/오타가 여기서 걸림
npx oxlint src        # 린트
npx vite build        # 프로덕션 빌드
```

추가로 확인한 것:
- **없는 키가 정말 에러가 나는지**: 임시 파일에 `t("board.nope")`를 써서 `tsc`가 실패하는 것 확인 후 삭제
- **실제 출력**: node로 i18next를 띄워 두 언어에서 몇 개 키를 출력 — `1 ticket / 5 tickets / 5건`, 값 끼우기 확인
- **키 개수 비교**: 영어(`_one` 제외)와 한국어 키 목록이 같은지(282 = 282)
- **남은 한국어 찾기**: 주석을 뺀 한국어 문자열 검색
  ```bash
  grep -rnP '[가-힣]' src --include=*.ts --include=*.tsx \
    | grep -v "shared/i18n/locales" | grep -v components/ui \
    | grep -vP ':\d+:\s*(//|\*|/\*|\{/\*)'
  ```
  남은 것이 사람 이름·mock 데이터·`·` 같은 기호뿐인지 눈으로 확인
- 백엔드 테스트(`dotnet test`)

> 브라우저로 직접 열어 보는 확인은 별도로 해야 한다(헤더 이름 메뉴 → 언어 → English).

---

## 7. 앞으로 할 때

### 새 문구 추가
1. `locales/en.ts`에 키 추가 (숫자가 붙으면 `_one`/`_other`)
2. `locales/ko.ts`에 같은 키 추가 (안 하면 컴파일 에러로 알려 줌)
3. 코드에서 `t("섹션.키")`

### 새 언어 추가 (예: 일본어)
1. `locales/ja.ts` — `export const ja: LocaleShape<typeof en> = { ... }`
2. `index.ts` — `SUPPORTED_LANGUAGES`에 `"ja"`, `LANGUAGE_NAMES`에 `"日本語"`, `resources`에 `ja`, `detectLanguage`에 `ja` 판별
3. 백엔드 `Shared/SupportedLocales.cs`에 `"ja"`
4. 날짜 형식은 `<html lang="ja">`로 자동

### 2단계: 서버 메시지 (완료, 2026-12-16)
- **요청 언어**: `Program.cs`의 `UseRequestLocalization` — `Accept-Language` 헤더만 본다(쿼리스트링·쿠키 제공자는 뺌). 지원 언어는 `SupportedLocales`(ko, en), 헤더가 없거나 모르는 언어면 한국어. `en-US`처럼 지역이 붙어도 `en`으로 맞춰진다.
- **요청 밖(백그라운드 작업)**: `CultureInfo.DefaultThreadCurrentUICulture = ko` — 서버 OS가 영문 Windows여도 한국어.
- **문구**: `Shared/Localization/Messages.cs` 한 곳. 문구마다 `T("한국어", "English")`로 나란히 적는다 → 한쪽이 빠지면 컴파일이 안 된다(프론트 `ko.ts`가 `en.ts` 키를 강제하는 것과 같은 목적). 값이 들어가는 문구는 메서드(`Messages.FileTooLarge(maxMb, name)`).
  - .resx(IStringLocalizer) 대신 이걸 고른 이유: 문구가 약 60개로 적고, 두 언어를 한 줄에서 보며 고치기 쉽고, 키 오타가 컴파일 에러가 된다. 언어가 3개 이상이 되면 resx로 옮기는 것을 검토.
- **관리자 일반 설정**: `AppSettingDefinition`의 `Label`/`Description`/`Unit`이 `LocalizedText(Ko, En)` — 응답 DTO에는 `.Current`(요청 언어 쪽)만 실린다. 화면 수정 없음.
- **새 오류 메시지를 추가할 때**: 서비스에 문자열을 직접 쓰지 말고 `Messages`에 추가.
- **대상이 아닌 것**: 로그·예외 메시지(개발자용), 게시판 그룹 label(화면이 key로 번역), 사람이 입력한 사유(재오픈 사유 등 — 번역하지 않음).
- **시스템이 남기는 상태 변경 사유**(자동 종료, SLA 정지 자동 해제): 처음엔 상태 이벤트 `Reason`에 한국어 문장만 저장돼 영어 화면에서도 한국어였다. 2026-12-16에 `TicketStatusEvent.SystemReason`(코드) + `SystemReasonValue`(자동 종료 일수)를 추가해 화면이 코드로 번역한다(`CommentTimeline.systemReasonText`, locales `comments.timeline.systemReason.*`). 한국어 문장은 감사 기록용으로 계속 저장하고, 코드가 없거나 번역할 수 없으면 그 문장을 그대로 보여 준다. 기존 이벤트는 마이그레이션 `AddStatusEventSystemReason`이 문장을 보고 코드를 채운다.
- 테스트: `tests/Itsm.Api.Tests/Localization/ServerMessageLanguageTests.cs` (en / en-US / ko / 헤더 없음 / fr, 관리자 설정 이름).

### 3단계: 알림 메일 (완료, 2026-12-16)
- **기준은 받는 사람**: `NotificationRecipient.Locale` = `User.Locale`. 요청 언어(`CurrentUICulture`)를 쓰면 안 된다 — 한국 직원이 만든 티켓의 알림도 미국 직원에게는 영어로 가야 하므로. 그래서 메일은 `.Current`가 아니라 `LocalizedText.For(locale)`로 고른다.
- `User.Locale`이 없으면(한 번도 접속하지 않은 사람 — 대리 접수된 요청자 등) 한국어. 화면을 한 번 열면 `useSyncMyLanguage`가 저장한다.
- 메일 고정 문구: `Features/Notifications/TicketCreatedContent.cs`의 `Text`. 받는 사람 역할은 `NotificationRole` enum으로 넘기고 메일에서 번역. 유형·우선순위는 `Shared/EnumLabels`(`LocalizedText`, 프론트 `enums` 문구와 같게).
- 번역하지 않는 것: 티켓 제목·요청 내용·사람 이름·부서, 개발용 `RedirectTo` 안내 줄. 날짜는 두 언어 모두 `2026-12-15 09:30 (GMT+9)`.
- 테스트: `TicketNotificationTests.메일_언어는_받는_사람의_언어를_따른다`.

---

## 관련 파일 목록

| 파일 | 역할 |
|---|---|
| `ClientApp/src/shared/i18n/index.ts` | 초기화, 언어 결정, `t` / `setLanguage` / `getLanguage` |
| `ClientApp/src/shared/i18n/locales/en.ts` | 영어 문구(키 기준) |
| `ClientApp/src/shared/i18n/locales/ko.ts` | 한국어 문구 |
| `ClientApp/src/shared/i18n/locales/types.ts` | `LocaleShape` |
| `ClientApp/src/shared/i18n/i18next.d.ts` | 키 타입 검사 |
| `ClientApp/src/shared/i18n/LanguageRoot.tsx` | 언어 변경 시 다시 그리기 |
| `ClientApp/src/shared/lib/enumMeta.ts` | 상태·우선순위·유형 라벨(getter), `labelRecord` |
| `ClientApp/src/features/board/labels.ts` | Group by/Sort 라벨, `groupLabel` |
| `ClientApp/src/features/me/api.ts` | `useSyncMyLanguage`, `useChangeLanguage` |
| `ClientApp/src/features/board/AppHeader.tsx` | 언어 선택 메뉴 |
| `ClientApp/src/shared/api/client.ts` | `Accept-Language` 헤더 |
| `Itsm.Api/Domain/User.cs`, `Features/Me/MeController.cs`, `Shared/SupportedLocales.cs` | 언어 저장(서버) |
| `Itsm.Api/Shared/Localization/Messages.cs` | 서버 문구(오류 메시지) 한국어·영어, `LocalizedText` |
| `Itsm.Api/Program.cs` (`UseRequestLocalization`) | 요청 언어 = Accept-Language |
