import type { ReactNode } from "react"
import { t } from "@/shared/i18n"

// 상세 모달의 상세 보기와 새 티켓 작성 화면이 함께 쓰는 레이아웃 조각.

export function SectionLabel({ children }: { children: ReactNode }) {
  return <div className="mb-2 text-[11px] font-bold tracking-wide text-muted-foreground uppercase">{children}</div>
}

/** 섹션 제목 옆 "변경됨" 표시 — 저장하지 않은 변경이 있는 섹션. */
export function ChangedMark({ show }: { show: boolean }) {
  if (!show) return null
  return (
    <span className="ml-1.5 rounded bg-primary/15 px-1.5 py-px text-[10px] font-semibold tracking-normal text-primary normal-case">
      {t("common.changed")}
    </span>
  )
}

export function MetaRow({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="flex items-center justify-between gap-3 py-1.5 text-xs">
      <span className="text-muted-foreground">{label}</span>
      <span className="text-right font-medium text-foreground">{children}</span>
    </div>
  )
}

/** 본문(왼쪽, 독립 스크롤) + 사이드바(오른쪽, 독립 스크롤) 2단 그리드. */
export function DetailColumns({ main, aside }: { main: ReactNode; aside: ReactNode }) {
  return (
    <div className="grid min-h-0 flex-1 grid-cols-1 md:grid-cols-[minmax(0,1fr)_340px]">
      <div className="min-h-0 overflow-y-auto px-7 py-6">{main}</div>
      <aside className="min-h-0 overflow-y-auto border-t border-border bg-secondary/40 px-5 py-6 md:border-t-0 md:border-l">
        {aside}
      </aside>
    </div>
  )
}
