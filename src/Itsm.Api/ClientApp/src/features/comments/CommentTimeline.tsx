import { useMemo, useState } from "react"
import type { TicketTimelineEntryDto } from "@/features/tickets/types"
import { PING_PONG_META, STATUS_META } from "@/shared/lib/enumMeta"
import { formatDateTime } from "@/shared/lib/format"
import { cn } from "@/lib/utils"
import { t } from "@/shared/i18n"

function statusChangeText(entry: TicketTimelineEntryDto): string {
  const parts: string[] = []
  if (entry.fromStatus && entry.toStatus && entry.fromStatus !== entry.toStatus) {
    parts.push(
      t("comments.timeline.statusChanged", {
        from: STATUS_META[entry.fromStatus].label,
        to: STATUS_META[entry.toStatus].label,
      }),
    )
  } else if (entry.toStatus) {
    parts.push(t("comments.timeline.statusKept", { status: STATUS_META[entry.toStatus].label }))
  }
  if (entry.isSlaPauseEvent) {
    parts.push(
      entry.pingPongReason
        ? t("comments.timeline.slaPaused", { reason: PING_PONG_META[entry.pingPongReason] })
        : t("comments.timeline.slaResumed"),
    )
  }
  const reason = systemReasonText(entry) ?? entry.reason
  if (reason) parts.push(t("comments.timeline.reason", { reason }))
  return parts.join(" · ") || t("comments.timeline.statusChange")
}

/** 시스템이 남긴 사유는 DB의 한국어 문장 대신 코드로 번역한다. 번역할 수 없으면 null(저장된 문장을 그대로 씀). */
function systemReasonText(entry: TicketTimelineEntryDto): string | null {
  switch (entry.systemReason) {
    case "AutoClosed":
      return entry.systemReasonValue != null
        ? t("comments.timeline.systemReason.AutoClosed", { count: entry.systemReasonValue })
        : null
    case "SlaPauseAutoReleased":
      return t("comments.timeline.systemReason.SlaPauseAutoReleased")
    default:
      return null
  }
}

function fieldChangeText(entry: TicketTimelineEntryDto): string {
  if (!entry.field) return ""
  return t(`comments.timeline.fieldChange.${entry.field}`, {
    from: entry.oldValue ?? "—",
    to: entry.newValue ?? "—",
  })
}

function entryText(entry: TicketTimelineEntryDto): string | undefined {
  switch (entry.kind) {
    case "Comment":
      return entry.body
    case "FieldChange":
      return fieldChangeText(entry)
    default:
      return statusChangeText(entry)
  }
}

/** 처음에 보여줄 건수. 나머지는 "이전 활동 더 보기"로 이 단위만큼 펼친다. */
const PAGE_SIZE = 20

type TimelineFilter = "all" | "Comment" | "Internal" | "StatusChange" | "FieldChange"

/** "내부 대화"는 이 티켓의 담당자에게만 보인다(서버가 canViewInternalNotes로 알려줌). "댓글"은 공개·내부를 모두 포함. */
const FILTERS: { value: TimelineFilter; internalOnly?: boolean }[] = [
  { value: "all" },
  { value: "Comment" },
  { value: "Internal", internalOnly: true },
  { value: "StatusChange" },
  { value: "FieldChange" },
]

function matchesFilter(entry: TicketTimelineEntryDto, filter: TimelineFilter): boolean {
  if (filter === "all") return true
  if (filter === "Internal") return entry.kind === "Comment" && entry.isInternal === true
  return entry.kind === filter
}

/**
 * 활동 내역(댓글 + 상태 변경 + 제목·분류·담당자 변경 이력). 최신이 위로 오도록 내림차순으로 표시하고,
 * 최근 PAGE_SIZE건만 그린 뒤 "이전 활동 더 보기"로 펼친다.
 * 데이터는 상세 DTO로 전부 받아오고 화면에서만 잘라낸다(서버 페이징 아님).
 * 다른 티켓으로 이동하면 필터/펼친 상태를 초기화하도록 부모에서 key={ticket.id}를 준다.
 */
export function CommentTimeline({
  timeline,
  canViewInternal,
}: {
  timeline: TicketTimelineEntryDto[]
  canViewInternal: boolean
}) {
  const [selectedFilter, setFilter] = useState<TimelineFilter>("all")
  const [visibleCount, setVisibleCount] = useState(PAGE_SIZE)
  // 보던 중 담당자에서 빠지면 "내부 대화" 탭이 사라지므로 전체로 돌린다.
  const filter = selectedFilter === "Internal" && !canViewInternal ? "all" : selectedFilter
  const filters = FILTERS.filter((f) => canViewInternal || !f.internalOnly)

  const sortedDesc = useMemo(
    () => [...timeline].sort((a, b) => new Date(b.createdAt).getTime() - new Date(a.createdAt).getTime()),
    [timeline],
  )
  const counts: Record<TimelineFilter, number> = useMemo(
    () => ({
      all: timeline.length,
      Comment: timeline.filter((e) => matchesFilter(e, "Comment")).length,
      Internal: timeline.filter((e) => matchesFilter(e, "Internal")).length,
      StatusChange: timeline.filter((e) => matchesFilter(e, "StatusChange")).length,
      FieldChange: timeline.filter((e) => matchesFilter(e, "FieldChange")).length,
    }),
    [timeline],
  )

  const filtered = sortedDesc.filter((e) => matchesFilter(e, filter))
  const visible = filtered.slice(0, visibleCount)
  const hiddenCount = filtered.length - visible.length

  const changeFilter = (next: TimelineFilter) => {
    setFilter(next)
    setVisibleCount(PAGE_SIZE)
  }

  return (
    <div>
      <div className="flex w-fit gap-0.5 rounded-md bg-muted p-0.5">
        {filters.map((f) => (
          <button
            key={f.value}
            type="button"
            onClick={() => changeFilter(f.value)}
            className={cn(
              "rounded px-3 py-1 text-[11.5px] font-bold text-muted-foreground",
              filter === f.value && "bg-card text-foreground",
            )}
          >
            {t(`comments.timeline.filters.${f.value}`)}
            <span className="ml-1 font-mono text-[10.5px] font-normal">{counts[f.value]}</span>
          </button>
        ))}
      </div>

      {visible.length === 0 ? (
        <p className="mt-3 text-xs text-muted-foreground">
          {filter === "all" ? t("comments.timeline.empty") : t("comments.timeline.emptyFiltered")}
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
          {t("comments.timeline.showMore", { count: hiddenCount })}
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
          <div key={`${entry.kind}-${entry.commentId ?? entry.statusEventId ?? entry.fieldChangeId}-${entry.createdAt}`} className="relative flex gap-2.5 pb-4">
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
                      {entry.isInternal ? t("comments.timeline.internal") : t("comments.timeline.public")}
                    </span>
                  )}
                </span>
                <span className="font-mono text-[10.5px] whitespace-nowrap text-muted-foreground">
                  {formatDateTime(entry.createdAt)}
                </span>
              </div>
              <div className="mt-1 text-[12.5px] leading-relaxed text-muted-foreground">
                {entryText(entry)}
              </div>
            </div>
          </div>
        )
      })}
    </div>
  )
}
