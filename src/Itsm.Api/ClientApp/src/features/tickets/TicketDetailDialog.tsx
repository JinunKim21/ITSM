import { useEffect, useState } from "react"
import { useNavigate, useParams } from "react-router-dom"
import { useQueryClient } from "@tanstack/react-query"
import { toast } from "sonner"
import { Dialog, DialogContent, DialogDescription, DialogTitle } from "@/components/ui/dialog"
import { Button } from "@/components/ui/button"
import { ApiError } from "@/shared/api/client"
import { ticketKeys } from "@/shared/api/queryKeys"
import { isVersionConflict } from "@/shared/api/versionConflict"
import { useTicketQuery, useUpdateTicketMutation } from "./api"
import { useTicketEdits } from "./useTicketEdits"
import { useConfirm } from "@/shared/components/confirm/useConfirm"
import { ChangedMark, DetailColumns, MetaRow, SectionLabel } from "./detailLayout"
import { NewTicketForm } from "./NewTicketForm"
import { useClassificationsQuery } from "@/features/classification/api"
import { ClassificationSelect } from "@/features/classification/ClassificationSelect"
import { formatDateTime, formatPausedDuration } from "@/shared/lib/format"
import { StatusBadge, PingPongTag } from "@/features/status-workflow/StatusBadge"
import { SlaTag } from "@/features/sla/SlaTag"
import { AssigneeSection } from "@/features/assignees/AssigneeSection"
import { ObserverSection } from "@/features/observers/ObserverSection"
import { StatusSection } from "@/features/status-workflow/StatusSection"
import { CommentTimeline } from "@/features/comments/CommentTimeline"
import { CommentComposer } from "@/features/comments/CommentComposer"
import { AttachmentSection } from "@/features/attachments/AttachmentSection"
import { LinkIcon, LockIcon } from "lucide-react"
import { Trans } from "react-i18next"
import { t } from "@/shared/i18n"

/**
 * 티켓 상세 모달. (이전에는 오른쪽 Sheet 드로어였음 — 본문/타임라인을 넓게 보기 위해 모달로 교체.)
 * 왼쪽: 요청 내용 · 연관 티켓 · 활동 내역(댓글+상태이력)+댓글 입력 — 독립 스크롤.
 * 오른쪽 사이드바: 상태/지연 사유 · 담당자 · 참조자 · 상세 정보(시스템·카테고리 변경 포함) — 독립 스크롤.
 *   사이드바 변경은 바로 반영하지 않고 하단 저장 바의 "저장"으로 한 번에 보낸다(useTicketEdits, PATCH /api/tickets/{id}).
 *   저장하지 않은 채 닫거나 다른 티켓으로 가면 확인을 받는다. 댓글은 자체 "등록" 버튼으로 따로 저장된다.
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
  // 종료된 티켓은 읽기 전용(서버도 수정·댓글·첨부를 거부한다).
  const isClosed = ticket?.status === "Closed"
  const edits = useTicketEdits(ticket)
  const classifications = useClassificationsQuery().data
  const save = useUpdateTicketMutation(ticket?.id ?? -1)
  const queryClient = useQueryClient()
  // 새 티켓 작성 모드에서 입력한 내용이 있는지(NewTicketForm이 알려 준다).
  const [isDraftDirty, setIsDraftDirty] = useState(false)
  const hasUnsaved = edits.isDirty || isDraftDirty

  // 저장하지 않은 변경이나 작성 중인 새 티켓이 있으면 새로고침·탭 닫기 때 브라우저 확인 창을 띄운다.
  useEffect(() => {
    if (!hasUnsaved) return
    const onBeforeUnload = (e: BeforeUnloadEvent) => e.preventDefault()
    window.addEventListener("beforeunload", onBeforeUnload)
    return () => window.removeEventListener("beforeunload", onBeforeUnload)
  }, [hasUnsaved])

  /** 저장하지 않은 변경을 버려도 되는지(모달 닫기·다른 티켓으로 이동 전). */
  const confirm = useConfirm()
  const confirmDiscard = async () => {
    if (isDraftDirty) {
      return confirm({
        title: t("ticket.new.discard.title"),
        description: t("ticket.new.discard.description"),
        confirmText: t("ticket.new.discard.confirm"),
        cancelText: t("ticket.new.discard.stay"),
        destructive: true,
      })
    }
    if (!edits.isDirty) return true
    return confirm({
      title: t("ticket.unsaved.title"),
      description: t("ticket.unsaved.leaveDescription", { summary: edits.summary.join("\n") }),
      confirmText: t("ticket.unsaved.leave"),
      cancelText: t("ticket.unsaved.stay"),
      destructive: true,
    })
  }

  const goTo = async (path: string) => {
    if (!(await confirmDiscard())) return
    edits.reset()
    navigate(path)
  }
  const close = () => goTo("/")

  const handleSave = () => {
    if (!ticket) return
    if (edits.blocker) {
      toast.error(edits.blocker)
      return
    }
    save.mutate(
      { body: edits.buildRequest(), version: ticket.version },
      {
        onSuccess: () => {
          edits.reset()
          toast.success(t("ticket.saved"))
        },
        onError: (err) => {
          if (isVersionConflict(err)) {
            // 다른 사람이 바꾼 내용 위에 내 담당자·참조자 목록을 덮어쓰지 않도록, 편집을 버리고 최신 내용을 다시 보여준다.
            edits.reset()
            toast.warning(t("ticket.versionConflict"))
            void queryClient.invalidateQueries({ queryKey: ticketKeys.all })
            return
          }
          toast.error(err instanceof ApiError ? err.message : t("ticket.saveFailed"))
        },
      },
    )
  }

  return (
    <Dialog open={id !== undefined} onOpenChange={(open) => !open && close()}>
      <DialogContent className="flex h-[88vh] flex-col gap-0 overflow-hidden p-0 sm:max-w-6xl">
        {isNew && <NewTicketForm onCancel={close} onDirtyChange={setIsDraftDirty} />}

        {!isNew && !ticket && (
          <>
            {/* Radix Dialog는 접근성상 Title이 항상 있어야 한다 */}
            <DialogTitle className="sr-only">{t("ticket.title")}</DialogTitle>
            <DialogDescription className="sr-only">{t("ticket.description")}</DialogDescription>
            <div className="p-6 text-sm">
              {ticketQuery.isError ? (
                <span className="text-destructive">{t("ticket.loadError")}</span>
              ) : (
                <span className="text-muted-foreground">{t("common.loading")}</span>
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
                {ticket.requesterName} · {ticket.systemName} · {ticket.categoryName} ·{" "}
                {t("ticket.receivedAt", { time: formatDateTime(ticket.createdAt) })}
              </DialogDescription>
            </div>

            {/* 본문 */}
            <DetailColumns
              main={
                <>
                {isClosed && (
                  <div className="mb-5 flex items-start gap-2 rounded-lg border border-border bg-muted px-3.5 py-3 text-xs text-foreground/80">
                    <LockIcon className="mt-0.5 size-3.5 shrink-0 text-muted-foreground" />
                    <span>{t("ticket.closedNotice")}</span>
                  </div>
                )}
                <SectionLabel>{t("ticket.sections.request")}</SectionLabel>
                <div className="rounded-lg border border-border bg-secondary px-4 py-3.5 text-[13.5px] leading-relaxed whitespace-pre-wrap text-foreground/85">
                  {ticket.description}
                </div>

                {ticket.duplicateOfTicketId && (
                  <div className="mt-6">
                    <SectionLabel>{t("ticket.sections.related")}</SectionLabel>
                    <button
                      type="button"
                      onClick={() => goTo(`/tickets/${ticket.duplicateOfTicketId}`)}
                      className="flex items-center gap-2 rounded-lg border border-border bg-secondary px-3 py-2.5 text-xs text-foreground/80 hover:border-priority-normal"
                    >
                      <LinkIcon className="size-3.5 text-priority-normal" />
                      <span>
                        <Trans
                          i18nKey="ticket.relatedLink"
                          values={{ id: ticket.duplicateOfTicketId }}
                          components={{ b: <b /> }}
                        />
                      </span>
                    </button>
                  </div>
                )}

                <div className="mt-6">
                  <AttachmentSection
                    key={ticket.id}
                    ticketId={ticket.id}
                    attachments={ticket.attachments}
                    readOnly={isClosed}
                  />
                </div>

                <div className="mt-6">
                  <SectionLabel>{t("ticket.sections.activity")}</SectionLabel>
                  {!isClosed && (
                    <CommentComposer
                      key={ticket.id}
                      ticketId={ticket.id}
                      canWriteInternal={ticket.canViewInternalNotes}
                      assignees={ticket.assignees}
                    />
                  )}
                  <div className={isClosed ? undefined : "mt-4"}>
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
                <StatusSection ticket={ticket} edits={edits} />

                <div className="mt-6">
                  <AssigneeSection
                    assignees={edits.assignees}
                    changed={edits.changed.assignees}
                    onAdd={edits.addAssignee}
                    onRemove={edits.removeAssignee}
                    readOnly={isClosed}
                  />
                </div>

                <div className="mt-5">
                  <ObserverSection
                    observers={edits.observers}
                    assigneeUserIds={edits.assignees.map((a) => a.userId)}
                    changed={edits.changed.observers}
                    onAdd={edits.addObserver}
                    onRemove={edits.removeObserver}
                    readOnly={isClosed}
                  />
                </div>

                <div className="mt-6">
                  <SectionLabel>
                    {t("ticket.sections.details")}
                    <ChangedMark show={edits.changed.system || edits.changed.category} />
                  </SectionLabel>
                  <div className="divide-y divide-border rounded-lg border border-border bg-background px-3">
                    {/* 시스템·카테고리는 잘못 분류된 티켓을 고칠 수 있게 여기서 바꾼다(하단 "저장"으로 함께 저장). */}
                    <MetaRow label={t("ticket.meta.system")}>
                      <ClassificationSelect
                        items={classifications?.systems}
                        value={edits.systemId}
                        onChange={edits.setSystemId}
                        placeholder={ticket.systemName}
                        disabled={isClosed}
                        className="h-7 w-44 text-xs"
                      />
                    </MetaRow>
                    <MetaRow label={t("ticket.meta.category")}>
                      <ClassificationSelect
                        items={classifications?.categories}
                        value={edits.categoryId}
                        onChange={edits.setCategoryId}
                        placeholder={ticket.categoryName}
                        disabled={isClosed}
                        className="h-7 w-44 text-xs"
                      />
                    </MetaRow>
                    <MetaRow label={t("ticket.meta.requester")}>{ticket.requesterName}</MetaRow>
                    <MetaRow label={t("ticket.meta.requesterCompany")}>{ticket.requesterCompany || "—"}</MetaRow>
                    {/* 등록자(Creator) = 최초 접수 상태 이벤트의 행위자. 요청자와 다를 수 있다(대리 접수). */}
                    <MetaRow label={t("ticket.meta.creator")}>
                      {ticket.timeline.find((e) => e.kind === "StatusChange" && e.fromStatus == null)?.changedByName ?? "—"}
                    </MetaRow>
                    <MetaRow label={t("ticket.meta.received")}>{formatDateTime(ticket.createdAt)}</MetaRow>
                    <MetaRow label={t("ticket.meta.updated")}>{formatDateTime(ticket.updatedAt)}</MetaRow>
                    {ticket.resolvedAt && <MetaRow label={t("ticket.meta.resolved")}>{formatDateTime(ticket.resolvedAt)}</MetaRow>}
                    {ticket.closedAt && <MetaRow label={t("ticket.meta.closed")}>{formatDateTime(ticket.closedAt)}</MetaRow>}
                    <MetaRow label={t("ticket.meta.slaPaused")}>
                      {ticket.pausedDurationMinutes > 0 ? formatPausedDuration(ticket.pausedDurationMinutes) : "—"}
                    </MetaRow>
                  </div>
                </div>
                </>
              }
            />

            {/* 저장 바: 상태·지연 사유·담당자·참조자를 바꾸면 나타난다. 누르기 전엔 서버에 아무것도 가지 않는다. */}
            {edits.isDirty && (
              <div className="flex shrink-0 flex-wrap items-center gap-3 border-t border-primary/40 bg-primary/10 px-7 py-3">
                <div className="min-w-0 flex-1 text-xs">
                  <div className="font-semibold text-foreground">{t("ticket.unsaved.bar")}</div>
                  <div className="mt-0.5 truncate text-muted-foreground" title={edits.summary.join(" · ")}>
                    {edits.summary.join(" · ")}
                  </div>
                  {edits.blocker && <div className="mt-0.5 text-destructive">{edits.blocker}</div>}
                </div>
                <Button variant="outline" size="sm" onClick={edits.reset} disabled={save.isPending}>
                  {t("common.cancel")}
                </Button>
                <Button size="sm" onClick={handleSave} disabled={save.isPending}>
                  {save.isPending ? t("ticket.saving") : t("common.save")}
                </Button>
              </div>
            )}
          </>
        )}
      </DialogContent>
    </Dialog>
  )
}
