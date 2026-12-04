import type { TicketPriority } from "@/shared/api/types"
import { PRIORITY_META } from "@/shared/lib/enumMeta"
import { cn } from "@/lib/utils"

export function PriorityDot({ priority, className }: { priority: TicketPriority; className?: string }) {
  const meta = PRIORITY_META[priority]
  return (
    <span className={cn("inline-flex items-center gap-1.5 text-xs font-medium", meta.textClass, className)}>
      <span className={cn("size-1.5 shrink-0 rounded-full", meta.dotClass)} />
      {meta.label}
    </span>
  )
}
