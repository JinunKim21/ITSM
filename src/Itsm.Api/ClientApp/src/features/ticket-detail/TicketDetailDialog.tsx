import type { ReactNode } from "react"
import { useNavigate } from "react-router-dom"
import { useAppDispatch, useAppSelector } from "@/app/hooks"
import { closeTicketDrawer } from "@/app/uiSlice"
import { Dialog, DialogContent, DialogDescription, DialogTitle } from "@/components/ui/dialog"
import { useTicketQuery } from "@/api/tickets"
import { PRIORITY_META, TYPE_META } from "@/lib/statusMeta"
import { formatDateTime, formatPausedDuration } from "@/lib/format"
import { StatusBadge, PingPongTag } from "@/components/domain/StatusBadge"
import { PriorityDot } from "@/components/domain/PriorityDot"
import { SlaTag } from "@/components/domain/SlaTag"
import { AssigneeSection } from "./AssigneeSection"
import { ObserverSection } from "./ObserverSection"
import { StatusSection } from "./StatusSection"
import { CommentTimeline } from "@/features/comments/CommentTimeline"
import { CommentComposer } from "@/features/comments/CommentComposer"
import { LinkIcon } from "lucide-react"

function SectionLabel({ children }: { children: ReactNode }) {
  return <div className="mb-2 text-[11px] font-bold tracking-wide text-muted-foreground uppercase">{children}</div>
}

function MetaRow({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="flex items-center justify-between gap-3 py-1.5 text-xs">
      <span className="text-muted-foreground">{label}</span>
      <span className="text-right font-medium text-foreground">{children}</span>
    </div>
  )
}

/**
 * 티켓 상세 모달. (이전에는 오른쪽 Sheet 드로어였음 — 본문/타임라인을 넓게 보기 위해 모달로 교체.)
 * 왼쪽: 요청 내용 · 연관 티켓 · 활동 내역(댓글+상태이력)+댓글 입력 — 독립 스크롤.
 * 오른쪽 사이드바: 상태/지연 사유 · 담당자 · 참조자 · 상세 정보 — 독립 스크롤.
 * 열림 상태는 기존 그대로 Redux ui.selectedTicketId(openTicketDrawer/closeTicketDrawer)로 관리한다.
 */
export function TicketDetailDialog() {
  const dispatch = useAppDispatch()
  const navigate = useNavigate()
  const selectedTicketId = useAppSelector((s) => s.ui.selectedTicketId)
  const ticketQuery = useTicketQuery(selectedTicketId)
  const ticket = ticketQuery.data

  const close = () => {
    dispatch(closeTicketDrawer())
    navigate("/")
  }

  return (
    <Dialog open={selectedTicketId !== null} onOpenChange={(open) => !open && close()}>
      <DialogContent className="flex h-[88vh] flex-col gap-0 overflow-hidden p-0 sm:max-w-6xl">
        {!ticket && (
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

        {ticket && (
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
            <div className="grid min-h-0 flex-1 grid-cols-1 md:grid-cols-[minmax(0,1fr)_340px]">
              <div className="min-h-0 overflow-y-auto px-7 py-6">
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
                  <CommentTimeline timeline={ticket.timeline} />
                  <CommentComposer ticketId={ticket.id} />
                </div>
              </div>

              <aside className="min-h-0 overflow-y-auto border-t border-border bg-secondary/40 px-5 py-6 md:border-t-0 md:border-l">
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
              </aside>
            </div>
          </>
        )}
      </DialogContent>
    </Dialog>
  )
}
