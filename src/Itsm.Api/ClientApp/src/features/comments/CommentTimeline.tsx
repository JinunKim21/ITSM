import { useMemo, useState } from "react"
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

/** 처음에 보여줄 건수. 나머지는 "이전 활동 더 보기"로 이 단위만큼 펼친다. */
const PAGE_SIZE = 20

type TimelineFilter = "all" | "Comment" | "StatusChange"

const FILTERS: { value: TimelineFilter; label: string }[] = [
  { value: "all", label: "전체" },
  { value: "Comment", label: "댓글" },
  { value: "StatusChange", label: "상태 변경" },
]

/**
 * 활동 내역(댓글 + 상태 변경 이력). 최신이 위로 오도록 내림차순으로 표시하고,
 * 최근 PAGE_SIZE건만 그린 뒤 "이전 활동 더 보기"로 펼친다.
 * 데이터는 상세 DTO로 전부 받아오고 화면에서만 잘라낸다(서버 페이징 아님).
 * 다른 티켓으로 이동하면 필터/펼친 상태를 초기화하도록 부모에서 key={ticket.id}를 준다.
 */
export function CommentTimeline({ timeline }: { timeline: TicketTimelineEntryDto[] }) {
  const [filter, setFilter] = useState<TimelineFilter>("all")
  const [visibleCount, setVisibleCount] = useState(PAGE_SIZE)

  const sortedDesc = useMemo(
    () => [...timeline].sort((a, b) => new Date(b.createdAt).getTime() - new Date(a.createdAt).getTime()),
    [timeline],
  )
  const counts: Record<TimelineFilter, number> = useMemo(
    () => ({
      all: timeline.length,
      Comment: timeline.filter((e) => e.kind === "Comment").length,
      StatusChange: timeline.filter((e) => e.kind === "StatusChange").length,
    }),
    [timeline],
  )

  const filtered = filter === "all" ? sortedDesc : sortedDesc.filter((e) => e.kind === filter)
  const visible = filtered.slice(0, visibleCount)
  const hiddenCount = filtered.length - visible.length

  const changeFilter = (next: TimelineFilter) => {
    setFilter(next)
    setVisibleCount(PAGE_SIZE)
  }

  return (
    <div>
      <div className="flex w-fit gap-0.5 rounded-md bg-muted p-0.5">
        {FILTERS.map((f) => (
          <button
            key={f.value}
            type="button"
            onClick={() => changeFilter(f.value)}
            className={cn(
              "rounded px-3 py-1 text-[11.5px] font-bold text-muted-foreground",
              filter === f.value && "bg-card text-foreground",
            )}
          >
            {f.label}
            <span className="ml-1 font-mono text-[10.5px] font-normal">{counts[f.value]}</span>
          </button>
        ))}
      </div>

      {visible.length === 0 ? (
        <p className="mt-3 text-xs text-muted-foreground">
          {filter === "all" ? "아직 활동 내역이 없어요." : "해당하는 활동 내역이 없어요."}
        </p>
      ) : (
        <TimelineList entries={visible} />
      )}

      {hiddenCount > 0 && (
        <button
          type="button"
          onClick={() => setVisibleCount((c) => c + PAGE_SIZE)}
          className="w-full rounded-md border border-border py-1.5 text-[11.5px] text-muted-foreground hover:border-priority-normal hover:text-foreground"
        >
          이전 활동 더 보기 (남은 {hiddenCount}건)
        </button>
      )}
    </div>
  )
}

function TimelineList({ entries: sorted }: { entries: TicketTimelineEntryDto[] }) {
  return (
    <div className="mt-3">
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
