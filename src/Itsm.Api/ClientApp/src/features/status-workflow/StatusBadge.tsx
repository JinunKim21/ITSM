import { PING_PONG_BADGE_CLASS, PING_PONG_META, STATUS_META } from "@/shared/lib/enumMeta"
import type { PingPongReason, TicketStatus } from "@/shared/api/types"
import { cn } from "@/lib/utils"
import { PauseIcon } from "lucide-react"

/** 목업의 .status-pill 대응. shadcn Badge를 쓰지 않고 상태 토큰 색을 직접 입혀서 pill 형태를 재현. */
export function StatusBadge({ status, className }: { status: TicketStatus; className?: string }) {
  const meta = STATUS_META[status]
  return (
    <span
      className={cn(
        "inline-flex items-center gap-1 rounded-full px-2.5 py-1 font-mono text-[11.5px] font-bold",
        meta.badgeClass,
        className,
      )}
    >
      {meta.label}
    </span>
  )
}

/** 핑퐁 지연 사유 표시 — 상태 뱃지 아래 보조 텍스트(목업 .pp-tag) 또는 별도 뱃지(상세 드로어)로 재사용. */
export function PingPongTag({
  reason,
  variant = "text",
  className,
}: {
  reason: PingPongReason
  variant?: "text" | "badge"
  className?: string
}) {
  if (variant === "badge") {
    return (
      <span
        className={cn(
          "inline-flex items-center gap-1 rounded-full px-2.5 py-1 font-mono text-[11.5px] font-bold",
          PING_PONG_BADGE_CLASS,
          className,
        )}
      >
        <PauseIcon className="size-3" />
        {PING_PONG_META[reason]}
      </span>
    )
  }
  return (
    <div className={cn("mt-1 flex items-center gap-1 text-[10.5px] font-semibold text-status-pingpong", className)}>
      <PauseIcon className="size-2.5" />
      {PING_PONG_META[reason]}
    </div>
  )
}
