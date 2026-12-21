import { useState, type FormEvent, type ReactNode } from "react"
import { toast } from "sonner"
import { useNavigate } from "react-router-dom"
import { Button } from "@/components/ui/button"
import { DialogDescription, DialogTitle } from "@/components/ui/dialog"
import { Input } from "@/components/ui/input"
import { Textarea } from "@/components/ui/textarea"
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select"
import { useCreateTicketMutation } from "./api"
import { DetailColumns, SectionLabel } from "./detailLayout"
import { ApiError } from "@/shared/api/client"
import { MOCK_USERS } from "@/shared/api/mockUsers"
import { PRIORITY_META } from "@/shared/lib/enumMeta"
import { useClassificationsQuery } from "@/features/classification/api"
import { ClassificationSelect } from "@/features/classification/ClassificationSelect"
import { AssigneePicker, type AssigneePickerItem } from "@/features/assignees/AssigneePicker"
import { ObserverPicker, type ObserverPickerItem } from "@/features/observers/ObserverPicker"
import type { TicketPriority } from "@/shared/api/types"
import { t } from "@/shared/i18n"

const PRIORITY_OPTIONS: TicketPriority[] = ["Normal", "Urgent"]

function userName(userId: number) {
  return MOCK_USERS.find((u) => u.id === userId)?.name
}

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
 * 함께 담당자·참조자까지 지정하고 한 번의 POST로 만든다. 성공하면 /tickets/{새id}로 이동해
 * 같은 모달이 그대로 상세 보기로 바뀐다.
 * 담당자는 추가한 순서대로 저장되고 첫 번째가 대표 담당자다(대표가 빠지면 다음 사람이 대표 — 서버 규칙과 동일).
 * 요청자는 직접 고른다(등록한 사람과 다를 수 있음 — 대리 접수). 등록한 사람은 서버가 현재 로그인 사용자로 기록한다.
 */
export function NewTicketForm() {
  const navigate = useNavigate()
  const createTicket = useCreateTicketMutation()
  const [requesterId, setRequesterId] = useState("")

  const [title, setTitle] = useState("")
  const [description, setDescription] = useState("")
  const classifications = useClassificationsQuery().data
  const [systemId, setSystemId] = useState<number | null>(null)
  const [categoryId, setCategoryId] = useState<number | null>(null)
  const [priority, setPriority] = useState<TicketPriority | "">("")
  const [assigneeIds, setAssigneeIds] = useState<number[]>([])
  const [observers, setObservers] = useState<ObserverPickerItem[]>([])

  const assignees: AssigneePickerItem[] = assigneeIds.map((userId, i) => ({
    userId,
    name: userName(userId) ?? `#${userId}`,
    isPrimary: i === 0,
  }))

  const isValid =
    title.trim().length > 0 && description.trim().length > 0 && requesterId !== "" && systemId !== null && categoryId !== null && priority !== ""

  const handleSubmit = (e: FormEvent) => {
    e.preventDefault()
    if (!isValid) return

    createTicket.mutate(
      {
        title: title.trim(),
        description: description.trim(),
        requesterId: Number(requesterId),
        systemId: systemId!,
        categoryId: categoryId!,
        priority: priority as TicketPriority,
        assignees: assigneeIds.map((userId, i) => ({ userId, isPrimary: i === 0 })),
        observers: observers.map(({ userId }) => ({ userId })),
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
                <Select value={requesterId} onValueChange={setRequesterId}>
                  <SelectTrigger id="new-ticket-requester" size="sm" className="w-full">
                    <SelectValue placeholder={t("ticket.new.select")} />
                  </SelectTrigger>
                  <SelectContent>
                    {MOCK_USERS.map((u) => (
                      <SelectItem key={u.id} value={String(u.id)}>
                        {u.name} · {u.department}
                      </SelectItem>
                    ))}
                  </SelectContent>
                </Select>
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
              <FieldRow label={t("ticket.meta.priority")} htmlFor="new-ticket-priority">
                <Select value={priority} onValueChange={(v) => setPriority(v as TicketPriority)}>
                  <SelectTrigger id="new-ticket-priority" size="sm" className="w-full">
                    <SelectValue placeholder={t("ticket.new.select")} />
                  </SelectTrigger>
                  <SelectContent>
                    {PRIORITY_OPTIONS.map((p) => (
                      <SelectItem key={p} value={p}>
                        {PRIORITY_META[p].label}
                      </SelectItem>
                    ))}
                  </SelectContent>
                </Select>
              </FieldRow>
            </div>

            <div className="mt-6">
              <SectionLabel>
                {t("ticket.new.assigneesLabel")}{" "}
                <span className="font-normal normal-case">{t("ticket.new.optional")}</span>
              </SectionLabel>
              <AssigneePicker
                assignees={assignees}
                onAdd={(userId) => {
                  setAssigneeIds((ids) => [...ids, userId])
                  // 담당자이면서 참조자일 수는 없다 — 참조자였다면 담당자로 옮긴다(서버 규칙과 동일).
                  setObservers((obs) => obs.filter((o) => o.userId !== userId))
                }}
                onRemove={(userId) => setAssigneeIds((ids) => ids.filter((id) => id !== userId))}
              />
            </div>

            <div className="mt-5">
              <SectionLabel>
                {t("ticket.new.observersLabel")} <span className="font-normal normal-case">{t("ticket.new.optional")}</span>
              </SectionLabel>
              <ObserverPicker
                observers={observers}
                excludeUserIds={assigneeIds}
                onAdd={(userId) => {
                  const name = userName(userId)
                  if (name) setObservers((obs) => [...obs, { userId, name }])
                }}
                onRemove={(userId) => setObservers((obs) => obs.filter((o) => o.userId !== userId))}
              />
            </div>
          </>
        }
      />

      {/* 하단 버튼 */}
      <div className="flex shrink-0 items-center justify-end gap-2 border-t border-border px-7 py-3">
        <Button type="button" variant="outline" onClick={() => navigate("/")}>
          {t("common.cancel")}
        </Button>
        <Button type="submit" disabled={!isValid || createTicket.isPending}>
          {createTicket.isPending ? t("ticket.new.creating") : t("ticket.new.create")}
        </Button>
      </div>
    </form>
  )
}
