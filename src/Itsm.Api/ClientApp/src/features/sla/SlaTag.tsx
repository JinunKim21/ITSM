import type { ReactNode } from "react"
import type { TicketStatus } from "@/shared/api/types"
import { cn } from "@/lib/utils"
import { PauseIcon } from "lucide-react"
import { t } from "@/shared/i18n"

interface SlaTagProps {
  status: TicketStatus
  isSlaPaused: boolean
  isOverdue: boolean
  className?: string
}

/**
 * 목업의 slaLabel()과 동일한 4가지 상태(완료/정지중/초과/여유)를 그대로 재현.
 * "여유" 상태는 백엔드가 별도의 "임박(warn)" 판정을 내려주지 않아서(IsOverdue만 bool로 옴)
 * 목업 자체도 sla-ok 클래스를 "완료"와 "여유"에 같이 쓰던 것과 동일하게 status-resolved 색을 재사용한다.
 */
export function SlaTag({ status, isSlaPaused, isOverdue, className }: SlaTagProps) {
  if (status === "Resolved" || status === "Closed") {
    return <Tag className={className} colorClass="bg-status-resolved/10 text-status-resolved" label={t("sla.done")} />
  }
  if (isSlaPaused) {
    return (
      <Tag
        className={className}
        colorClass="bg-status-pingpong/10 text-status-pingpong"
        label={t("sla.paused")}
        icon={<PauseIcon className="size-2.5" />}
      />
    )
  }
  if (isOverdue) {
    return <Tag className={className} colorClass="bg-status-reopened/10 text-status-reopened" label={t("sla.overdue")} />
  }
  return <Tag className={className} colorClass="bg-status-resolved/10 text-status-resolved" label={t("sla.onTrack")} />
}

function Tag({
  colorClass,
  label,
  icon,
  className,
}: {
  colorClass: string
  label: string
  icon?: ReactNode
  className?: string
}) {
  return (
    <span
      className={cn(
        "inline-flex items-center gap-1 rounded-md px-2 py-0.5 font-mono text-[11px] font-bold",
        colorClass,
        className,
      )}
    >
      {icon}
      {label}
    </span>
  )
}
