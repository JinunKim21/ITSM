import type { TicketTimelineEntryDto } from "@/features/tickets/types"
import { PING_PONG_META, STATUS_META } from "@/shared/lib/enumMeta"
import { formatDateTime } from "@/shared/lib/format"
import { cn } from "@/lib/utils"

function statusChangeText(entry: TicketTimelineEntryDto): string {
  const parts: string[] = []
  if (entry.fromStatus && entry.toStatus && entry.fromStatus !== entry.toStatus) {
    parts.push(`${STATUS_META[entry.fromStatus].label} → ${STATUS_META[entry.toStatus].label}(으)로 변경`)
  } else if (entry.toStatus) {
    parts.push(`${STATUS_META[entry.toStatus].label} 상태 유지`)
  }
  if (entry.isSlaPauseEvent) {
    parts.push(entry.pingPongReason ? `SLA 정지 — ${PING_PONG_META[entry.pingPongReason]}` : "SLA 재개")
  }
  if (entry.reason) parts.push(`사유: ${entry.reason}`)
  return parts.join(" · ") || "상태 변경"
}

export function CommentTimeline({ timeline }: { timeline: TicketTimelineEntryDto[] }) {
  const sorted = [...timeline].sort((a, b) => new Date(a.createdAt).getTime() - new Date(b.createdAt).getTime())

  if (sorted.length === 0) {
    return <p className="text-xs text-muted-foreground">아직 활동 내역이 없어요.</p>
  }

  return (
    <div className="mt-1.5">
      {sorted.map((entry, idx) => {
        const isLast = idx === sorted.length - 1
        const isComment = entry.kind === "Comment"
        return (
          <div key={`${entry.kind}-${entry.commentId ?? entry.statusEventId}-${entry.createdAt}`} className="relative flex gap-2.5 pb-4">
            {!isLast && <span className="absolute top-4 bottom-0 left-[5px] w-px bg-border" />}
            <span
              className={cn(
                "mt-1 size-2.5 shrink-0 rounded-full",
                isComment ? "bg-priority-normal" : "bg-primary",
              )}
            />
            <div className="min-w-0 flex-1">
              <div className="flex items-baseline justify-between gap-2 text-xs">
                <span>
                  <span className="font-bold text-foreground">
                    {isComment ? entry.authorName : entry.changedByName}
                  </span>
                  {isComment && (
                    <span
                      className={cn(
                        "ml-1.5 rounded px-1.5 py-0.5 font-mono text-[9.5px]",
                        entry.isInternal ? "bg-status-pingpong/10 text-status-pingpong" : "bg-secondary text-muted-foreground",
                      )}
                    >
                      {entry.isInternal ? "내부" : "공개"}
                    </span>
                  )}
                </span>
                <span className="font-mono text-[10.5px] whitespace-nowrap text-muted-foreground">
                  {formatDateTime(entry.createdAt)}
                </span>
              </div>
              <div className="mt-1 text-[12.5px] leading-relaxed text-muted-foreground">
                {isComment ? entry.body : statusChangeText(entry)}
              </div>
            </div>
          </div>
        )
      })}
    </div>
  )
}
