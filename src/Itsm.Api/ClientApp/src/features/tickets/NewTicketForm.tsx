import { useEffect, useState, type FormEvent, type ReactNode } from "react"
import { toast } from "sonner"
import { useNavigate } from "react-router-dom"
import { Button } from "@/components/ui/button"
import { DialogDescription, DialogTitle } from "@/components/ui/dialog"
import { Input } from "@/components/ui/input"
import { Textarea } from "@/components/ui/textarea"
import { useCreateTicketMutation } from "./api"
import { DetailColumns, SectionLabel } from "./detailLayout"
import { ApiError } from "@/shared/api/client"
import { UserSearchPopover } from "@/features/users/UserSearchPopover"
import { useMeQuery } from "@/features/me/api"
import type { PickedUser } from "@/features/users/types"
import { useClassificationsQuery } from "@/features/classification/api"
import { ClassificationSelect } from "@/features/classification/ClassificationSelect"
import { AssigneePicker, type AssigneePickerItem } from "@/features/assignees/AssigneePicker"
import { ObserverPicker, type ObserverPickerItem } from "@/features/observers/ObserverPicker"
import { AttachmentLinkPicker } from "@/features/attachments/AttachmentLinkPicker"
import type { AddAttachmentRequest } from "@/features/attachments/types"
import { LengthCounter } from "@/shared/components/LengthCounter"
import { INPUT_LIMITS, tooLongMessage } from "@/shared/lib/inputLimits"
import { t } from "@/shared/i18n"
import { ChevronDownIcon } from "lucide-react"

function FieldRow({ label, htmlFor, children }: { label: string; htmlFor: string; children: ReactNode }) {
  return (
    <div className="flex items-center justify-between gap-3 py-1.5 text-xs">
      <label htmlFor={htmlFor} className="shrink-0 text-muted-foreground">
        {label}
      </label>
      <div className="w-44">{children}</div>
    </div>
  )
}

/**
 * 상세 모달의 "새 티켓" 모드(/tickets/new). 상세 화면과 같은 2단 레이아웃에서 제목·요청 내용과
 * 함께 첨부 링크·담당자·참조자까지 지정하고 한 번의 POST로 만든다. 성공하면 /tickets/{새id}로 이동해
 * 같은 모달이 그대로 상세 보기로 바뀐다.
 * 담당자는 추가한 순서대로 저장되고 첫 번째가 대표 담당자다(대표가 빠지면 다음 사람이 대표 — 서버 규칙과 동일).
 * 작성 중인 내용이 있는지는 onDirtyChange로 모달에 알리고, 닫기(취소·X·ESC) 확인은 모달이 한곳에서 한다.
 * 요청자는 직접 고른다(등록한 사람과 다를 수 있음 — 대리 접수). 등록한 사람은 서버가 현재 로그인 사용자로 기록한다.
 */
export function NewTicketForm({
  onCancel,
  onDirtyChange,
}: {
  onCancel: () => void
  onDirtyChange: (isDirty: boolean) => void
}) {
  const navigate = useNavigate()
  const createTicket = useCreateTicketMutation()
  const [requester, setRequester] = useState<PickedUser | null>(null)
  // 요청자는 대개 본인 — 검색 전에 나를 먼저 보여 준다(대리 접수면 이름을 검색).
  const me = useMeQuery().data

  const [title, setTitle] = useState("")
  const [description, setDescription] = useState("")
  const classifications = useClassificationsQuery().data
  const [systemId, setSystemId] = useState<number | null>(null)
  const [categoryId, setCategoryId] = useState<number | null>(null)
  const [assigneeUsers, setAssigneeUsers] = useState<PickedUser[]>([])
  const [observers, setObservers] = useState<ObserverPickerItem[]>([])

  const [links, setLinks] = useState<AddAttachmentRequest[]>([])
  const [hasLinkDraft, setHasLinkDraft] = useState(false)

  const assigneeIds = assigneeUsers.map((u) => u.id)
  const assignees: AssigneePickerItem[] = assigneeUsers.map((u, i) => ({ userId: u.id, name: u.name, isPrimary: i === 0 }))

  const isDirty =
    title.trim().length > 0 ||
    description.trim().length > 0 ||
    requester !== null ||
    systemId !== null ||
    categoryId !== null ||
    assigneeUsers.length > 0 ||
    observers.length > 0 ||
    links.length > 0 ||
    hasLinkDraft

  useEffect(() => {
    onDirtyChange(isDirty)
    // 티켓을 만들었거나 폼이 닫히면 더 지킬 내용이 없다.
    return () => onDirtyChange(false)
  }, [isDirty, onDirtyChange])

  const isValid =
    title.trim().length > 0 && description.trim().length > 0 && requester !== null && systemId !== null && categoryId !== null

  const handleSubmit = (e: FormEvent) => {
    e.preventDefault()
    if (!isValid) return
    const tooLong =
      tooLongMessage(t("ticket.new.titleLabel"), title, INPUT_LIMITS.title) ??
      tooLongMessage(t("ticket.sections.request"), description, INPUT_LIMITS.description)
    if (tooLong) {
      toast.error(tooLong)
      return
    }
    // 입력만 하고 "추가"를 누르지 않은 링크가 말없이 빠지지 않게
    if (hasLinkDraft) {
      toast.error(t("attachments.draftPending"))
      return
    }

    createTicket.mutate(
      {
        title: title.trim(),
        description: description.trim(),
        requesterId: requester!.id,
        systemId: systemId!,
        categoryId: categoryId!,
        assignees: assigneeIds.map((userId, i) => ({ userId, isPrimary: i === 0 })),
        observers: observers.map(({ userId }) => ({ userId })),
        attachments: links,
      },
      {
        onSuccess: (detail) => {
          toast.success(t("ticket.new.created", { number: detail.ticketNumber }))
          navigate(`/tickets/${detail.id}`, { replace: true })
        },
        onError: (err) => {
          toast.error(err instanceof ApiError ? err.message : t("ticket.new.createFailed"))
        },
      },
    )
  }

  return (
    <form onSubmit={handleSubmit} className="flex min-h-0 flex-1 flex-col">
      {/* 헤더 */}
      <div className="shrink-0 border-b border-border px-7 pt-5 pb-4 pr-14">
        <div className="flex items-center gap-2">
          <span className="font-mono text-[11px] text-muted-foreground">{t("ticket.new.badge")}</span>
        </div>
        <DialogTitle className="sr-only">{t("ticket.new.title")}</DialogTitle>
        <Input
          aria-label={t("ticket.new.titleLabel")}
          value={title}
          onChange={(e) => setTitle(e.target.value)}
          placeholder={t("ticket.new.titlePlaceholder")}
          className="mt-2 h-auto border-none px-0 font-display text-xl font-bold shadow-none focus-visible:ring-0 md:text-xl"
          autoFocus
        />
        <LengthCounter value={title} max={INPUT_LIMITS.title} />
        <DialogDescription className="mt-1 text-xs text-foreground/70">
          {t("ticket.new.hint")}
        </DialogDescription>
      </div>

      <DetailColumns
        main={
          <>
            <SectionLabel>{t("ticket.sections.request")}</SectionLabel>
            <Textarea
              aria-label={t("ticket.sections.request")}
              value={description}
              onChange={(e) => setDescription(e.target.value)}
              placeholder={t("ticket.new.descriptionPlaceholder")}
              className="min-h-48 rounded-lg bg-secondary px-4 py-3.5 text-[13.5px] leading-relaxed"
            />
            <LengthCounter value={description} max={INPUT_LIMITS.description} />

            <div className="mt-6">
              <SectionLabel>
                {t("attachments.label")} <span className="font-normal normal-case">{t("ticket.new.optional")}</span>
              </SectionLabel>
              <AttachmentLinkPicker links={links} onChange={setLinks} onDraftChange={setHasLinkDraft} />
            </div>

            <div className="mt-6">
              <SectionLabel>{t("ticket.sections.activity")}</SectionLabel>
              <p className="text-xs text-muted-foreground">{t("ticket.new.activityHint")}</p>
            </div>
          </>
        }
        aside={
          <>
            <SectionLabel>{t("ticket.sections.details")}</SectionLabel>
            <div className="divide-y divide-border rounded-lg border border-border bg-background px-3">
              <FieldRow label={t("ticket.meta.requester")} htmlFor="new-ticket-requester">
                <UserSearchPopover
                  onPick={setRequester}
                  suggestions={me ? [{ id: me.id, name: me.name, department: me.department, note: t("users.me") }] : []}
                >
                  <button
                    id="new-ticket-requester"
                    type="button"
                    className="flex h-7 w-full items-center justify-between gap-1.5 rounded-[min(var(--radius-md),10px)] border border-input bg-transparent pr-2 pl-2.5 text-left text-sm whitespace-nowrap transition-colors outline-none focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50 dark:bg-input/30 dark:hover:bg-input/50"
                  >
                    <span className={requester ? "truncate" : "truncate text-muted-foreground"}>
                      {requester ? requester.name : t("ticket.new.select")}
                    </span>
                    <ChevronDownIcon className="size-4 shrink-0 opacity-50" />
                  </button>
                </UserSearchPopover>
              </FieldRow>
              <FieldRow label={t("ticket.meta.system")} htmlFor="new-ticket-system">
                <ClassificationSelect
                  id="new-ticket-system"
                  items={classifications?.systems}
                  value={systemId}
                  onChange={setSystemId}
                />
              </FieldRow>
              <FieldRow label={t("ticket.meta.category")} htmlFor="new-ticket-category">
                <ClassificationSelect
                  id="new-ticket-category"
                  items={classifications?.categories}
                  value={categoryId}
                  onChange={setCategoryId}
                />
              </FieldRow>
            </div>

            <div className="mt-6">
              <SectionLabel>
                {t("ticket.new.assigneesLabel")}{" "}
                <span className="font-normal normal-case">{t("ticket.new.optional")}</span>
              </SectionLabel>
              <AssigneePicker
                assignees={assignees}
                onAdd={(user) => {
                  setAssigneeUsers((users) => [...users, user])
                  // 담당자이면서 참조자일 수는 없다 — 참조자였다면 담당자로 옮긴다(서버 규칙과 동일).
                  setObservers((obs) => obs.filter((o) => o.userId !== user.id))
                }}
                onRemove={(userId) => setAssigneeUsers((users) => users.filter((u) => u.id !== userId))}
              />
            </div>

            <div className="mt-5">
              <SectionLabel>
                {t("ticket.new.observersLabel")} <span className="font-normal normal-case">{t("ticket.new.optional")}</span>
              </SectionLabel>
              <ObserverPicker
                observers={observers}
                excludeUserIds={assigneeIds}
                onAdd={(user) => setObservers((obs) => [...obs, { userId: user.id, name: user.name }])}
                onRemove={(userId) => setObservers((obs) => obs.filter((o) => o.userId !== userId))}
              />
            </div>
          </>
        }
      />

      {/* 하단 버튼 */}
      <div className="flex shrink-0 items-center justify-end gap-2 border-t border-border px-7 py-3">
        <Button type="button" variant="outline" onClick={onCancel}>
          {t("common.cancel")}
        </Button>
        <Button type="submit" disabled={!isValid || createTicket.isPending}>
          {createTicket.isPending ? t("ticket.new.creating") : t("ticket.new.create")}
        </Button>
      </div>
    </form>
  )
}
