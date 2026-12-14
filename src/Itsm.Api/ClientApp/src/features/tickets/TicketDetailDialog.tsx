import { useNavigate, useParams } from "react-router-dom"
import { Dialog, DialogContent, DialogDescription, DialogTitle } from "@/components/ui/dialog"
import { useTicketQuery } from "./api"
import { DetailColumns, MetaRow, SectionLabel } from "./detailLayout"
import { NewTicketForm } from "./NewTicketForm"
import { PRIORITY_META, TYPE_META } from "@/shared/lib/enumMeta"
import { formatDateTime, formatPausedDuration } from "@/shared/lib/format"
import { StatusBadge, PingPongTag } from "@/features/status-workflow/StatusBadge"
import { PriorityDot } from "@/shared/components/PriorityDot"
import { SlaTag } from "@/features/sla/SlaTag"
import { AssigneeSection } from "@/features/assignees/AssigneeSection"
import { ObserverSection } from "@/features/observers/ObserverSection"
import { StatusSection } from "@/features/status-workflow/StatusSection"
import { CommentTimeline } from "@/features/comments/CommentTimeline"
import { CommentComposer } from "@/features/comments/CommentComposer"
import { LinkIcon } from "lucide-react"

/**
 * 티켓 상세 모달. (이전에는 오른쪽 Sheet 드로어였음 — 본문/타임라인을 넓게 보기 위해 모달로 교체.)
 * 왼쪽: 요청 내용 · 연관 티켓 · 활동 내역(댓글+상태이력)+댓글 입력 — 독립 스크롤.
 * 오른쪽 사이드바: 상태/지연 사유 · 담당자 · 참조자 · 상세 정보 — 독립 스크롤.
 * 열림 상태는 URL이 기준이다: /tickets/:id면 열리고, 닫으면 "/"로 돌아간다(딥링크·새로고침 유지).
 * 다른 화면에서 상세를 열 때는 navigate(`/tickets/${id}`)만 하면 된다.
 * /tickets/new는 같은 모달을 "새 티켓" 작성 모드(NewTicketForm)로 연다 — 만들면 /tickets/{새id}로 바뀌어 상세 보기가 된다.
 */
export function TicketDetailDialog() {
  const navigate = useNavigate()
  const { id } = useParams<{ id: string }>()
  const isNew = id === "new"
  const selectedTicketId = id && !isNew ? Number(id) : null
  const ticketQuery = useTicketQuery(selectedTicketId)
  const ticket = ticketQuery.data

  const close = () => navigate("/")

  return (
    <Dialog open={id !== undefined} onOpenChange={(open) => !open && close()}>
      <DialogContent className="flex h-[88vh] flex-col gap-0 overflow-hidden p-0 sm:max-w-6xl">
        {isNew && <NewTicketForm />}

        {!isNew && !ticket && (
          <>
            {/* Radix Dialog는 접근성상 Title이 항상 있어야 한다 */}
            <DialogTitle className="sr-only">티켓 상세</DialogTitle>
            <DialogDescription className="sr-only">티켓 상세 정보</DialogDescription>
            <div className="p-6 text-sm">
              {ticketQuery.isError ? (
                <span className="text-destructive">티켓 정보를 불러오지 못했어요.</span>
              ) : (
                <span className="text-muted-foreground">불러오는 중...</span>
              )}
            </div>
          </>
        )}

        {!isNew && ticket && (
          <>
            {/* 헤더 */}
            <div className="shrink-0 border-b border-border px-7 pt-5 pb-4 pr-14">
              <div className="flex flex-wrap items-center gap-2">
                <span className="font-mono text-[11px] text-muted-foreground">{ticket.ticketNumber}</span>
                <StatusBadge status={ticket.status} />
                {ticket.pingPongReason && <PingPongTag reason={ticket.pingPongReason} variant="badge" />}
                <SlaTag status={ticket.status} isSlaPaused={ticket.isSlaPaused} isOverdue={ticket.isOverdue} />
              </div>
              <DialogTitle className="mt-2 font-display text-xl leading-snug font-bold">{ticket.title}</DialogTitle>
              <DialogDescription className="mt-1 text-xs text-foreground/70">
                {ticket.requesterName} · {TYPE_META[ticket.type]} · {PRIORITY_META[ticket.priority].label} ·{" "}
                {formatDateTime(ticket.createdAt)} 접수
              </DialogDescription>
            </div>

            {/* 본문 */}
            <DetailColumns
              main={
                <>
                <SectionLabel>요청 내용</SectionLabel>
                <div className="rounded-lg border border-border bg-secondary px-4 py-3.5 text-[13.5px] leading-relaxed whitespace-pre-wrap text-foreground/85">
                  {ticket.description}
                </div>

                {ticket.duplicateOfTicketId && (
                  <div className="mt-6">
                    <SectionLabel>연관 티켓</SectionLabel>
                    <button
                      type="button"
                      onClick={() => navigate(`/tickets/${ticket.duplicateOfTicketId}`)}
                      className="flex items-center gap-2 rounded-lg border border-border bg-secondary px-3 py-2.5 text-xs text-foreground/80 hover:border-priority-normal"
                    >
                      <LinkIcon className="size-3.5 text-priority-normal" />
                      <b>#{ticket.duplicateOfTicketId}</b> 티켓과 연관됨 — 클릭해서 열기
                    </button>
                  </div>
                )}

                <div className="mt-6">
                  <SectionLabel>활동 내역</SectionLabel>
                  <CommentComposer
                    key={ticket.id}
                    ticketId={ticket.id}
                    canWriteInternal={ticket.canViewInternalNotes}
                    assignees={ticket.assignees}
                  />
                  <div className="mt-4">
                    <CommentTimeline
                      key={ticket.id}
                      timeline={ticket.timeline}
                      canViewInternal={ticket.canViewInternalNotes}
                    />
                  </div>
                </div>
                </>
              }
              aside={
                <>
                <StatusSection ticket={ticket} />

                <div className="mt-6">
                  <AssigneeSection ticketId={ticket.id} assignees={ticket.assignees} />
                </div>

                <div className="mt-5">
                  <ObserverSection ticketId={ticket.id} observers={ticket.observers} assignees={ticket.assignees} />
                </div>

                <div className="mt-6">
                  <SectionLabel>상세 정보</SectionLabel>
                  <div className="divide-y divide-border rounded-lg border border-border bg-background px-3">
                    <MetaRow label="요청자">{ticket.requesterName}</MetaRow>
                    {/* 등록자(Creator) = 최초 접수 상태 이벤트의 행위자. 요청자와 다를 수 있다(대리 접수). */}
                    <MetaRow label="등록자">
                      {ticket.timeline.find((e) => e.kind === "StatusChange" && e.fromStatus == null)?.changedByName ?? "—"}
                    </MetaRow>
                    <MetaRow label="유형">{TYPE_META[ticket.type]}</MetaRow>
                    <MetaRow label="우선순위">
                      <PriorityDot priority={ticket.priority} />
                    </MetaRow>
                    <MetaRow label="접수">{formatDateTime(ticket.createdAt)}</MetaRow>
                    <MetaRow label="최근 변경">{formatDateTime(ticket.updatedAt)}</MetaRow>
                    {ticket.resolvedAt && <MetaRow label="해결">{formatDateTime(ticket.resolvedAt)}</MetaRow>}
                    {ticket.closedAt && <MetaRow label="종료">{formatDateTime(ticket.closedAt)}</MetaRow>}
                    <MetaRow label="SLA 정지 누적">
                      {ticket.pausedDurationMinutes > 0 ? formatPausedDuration(ticket.pausedDurationMinutes) : "—"}
                    </MetaRow>
                  </div>
                </div>
                </>
              }
            />
          </>
        )}
      </DialogContent>
    </Dialog>
  )
}
