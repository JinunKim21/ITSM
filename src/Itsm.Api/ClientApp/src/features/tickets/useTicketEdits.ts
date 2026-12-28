import { useState } from "react"
import type { AssigneePickerItem } from "@/features/assignees/AssigneePicker"
import type { ObserverPickerItem } from "@/features/observers/ObserverPicker"
import { PING_PONG_META, STATUS_META } from "@/shared/lib/enumMeta"
import type { PingPongReason, TicketStatus } from "@/shared/api/types"
import type { TicketDetailDto, UpdateTicketRequest } from "./types"
import { INPUT_LIMITS, tooLongMessage } from "@/shared/lib/inputLimits"
import { t } from "@/shared/i18n"
import { useClassificationsQuery } from "@/features/classification/api"

// 상세 모달의 "저장 전 변경 사항". 상태·지연 사유·담당자·참조자·시스템·카테고리는 고르는 즉시 서버에 보내지 않고 여기 모아 두었다가
// "저장"을 눌렀을 때 PATCH /api/tickets/{id} 한 번으로 보낸다 — 잘못 누른 것까지 알림(메일)이 가지 않게,
// 그리고 저장 1번 = 알림 1건이 되도록.
//
// 서버 값 위에 "바꾼 필드만" 덮어쓰는 방식이라, 상세가 다시 불려와도 손대지 않은 필드는 최신 서버 값을 보여준다.
// 편집 내용은 티켓 id에 묶여 있어 다른 티켓으로 바뀌면 자동으로 비워진다.

interface Edits {
  status?: TicketStatus
  statusReason?: string
  /** undefined = 안 건드림, null = 지연 사유 해제 */
  pingPongReason?: PingPongReason | null
  assignees?: AssigneePickerItem[]
  observers?: ObserverPickerItem[]
  systemId?: number
  categoryId?: number
}

const sameIds = (a: { userId: number }[], b: { userId: number }[]) =>
  a.length === b.length && a.every((x) => b.some((y) => y.userId === x.userId))

export function useTicketEdits(ticket: TicketDetailDto | undefined) {
  const [state, setState] = useState<{ ticketId: number | null; edits: Edits }>({ ticketId: null, edits: {} })
  // 종료된 티켓은 읽기 전용 — 편집 중에 다른 사람이나 자동 종료로 닫혔다면 저장할 수 없는 편집이므로 버린다.
  const edits = ticket && ticket.status !== "Closed" && state.ticketId === ticket.id ? state.edits : {}

  const update = (patch: Partial<Edits>) => {
    if (!ticket) return
    setState({ ticketId: ticket.id, edits: { ...edits, ...patch } })
  }
  const reset = () => setState({ ticketId: null, edits: {} })
  const classifications = useClassificationsQuery().data
  const systemName = (id: number) => classifications?.systems.find((s) => s.id === id)?.name ?? `#${id}`
  const categoryName = (id: number) => classifications?.categories.find((c) => c.id === id)?.name ?? `#${id}`

  // ---- 화면에 보여줄 값(서버 값 + 편집) ----
  const serverAssignees: AssigneePickerItem[] =
    ticket?.assignees.map((a) => ({ userId: a.userId, name: a.name, isPrimary: a.isPrimary })) ?? []
  const serverObservers: ObserverPickerItem[] = ticket?.observers.map((o) => ({ userId: o.userId, name: o.name })) ?? []

  const status = edits.status ?? ticket?.status ?? "Received"
  // InProgress가 아니게 바뀌면 서버가 지연 사유를 자동 해제하므로 화면도 "없음"으로 보여준다.
  const pingPongReason =
    status !== "InProgress" ? null : edits.pingPongReason !== undefined ? edits.pingPongReason : (ticket?.pingPongReason ?? null)
  const assignees = edits.assignees ?? serverAssignees
  const observers = edits.observers ?? serverObservers
  const statusReason = edits.statusReason ?? ""
  const systemId = edits.systemId ?? ticket?.systemId ?? 0
  const categoryId = edits.categoryId ?? ticket?.categoryId ?? 0

  // ---- 바뀐 것 ----
  const statusChanged = !!ticket && status !== ticket.status
  const pingPongChanged = !!ticket && pingPongReason !== (statusChanged && status !== "InProgress" ? null : ticket.pingPongReason)
  const assigneesChanged =
    !!edits.assignees &&
    (!sameIds(edits.assignees, serverAssignees) ||
      edits.assignees.find((a) => a.isPrimary)?.userId !== serverAssignees.find((a) => a.isPrimary)?.userId)
  const observersChanged = !!edits.observers && !sameIds(edits.observers, serverObservers)
  const systemChanged = !!ticket && systemId !== ticket.systemId
  const categoryChanged = !!ticket && categoryId !== ticket.categoryId
  const isDirty = statusChanged || pingPongChanged || assigneesChanged || observersChanged || systemChanged || categoryChanged

  /** 저장할 수 없는 이유(재오픈 사유가 없거나 너무 김). 없으면 null. */
  const blocker =
    statusChanged && status === "Reopened"
      ? statusReason.trim()
        ? tooLongMessage(t("status.reopenReasonLabel"), statusReason, INPUT_LIMITS.statusReason)
        : t("ticket.edits.reopenReasonRequired")
      : null

  /** 저장 전에 보여줄 변경 요약. */
  const summary: string[] = []
  if (ticket) {
    if (statusChanged) summary.push(t("ticket.edits.status", { from: STATUS_META[ticket.status].label, to: STATUS_META[status].label }))
    if (systemChanged) summary.push(t("ticket.edits.system", { from: ticket.systemName, to: systemName(systemId) }))
    if (categoryChanged) summary.push(t("ticket.edits.category", { from: ticket.categoryName, to: categoryName(categoryId) }))
    if (pingPongChanged)
      summary.push(
        t("ticket.edits.pingPong", {
          reason: pingPongReason ? PING_PONG_META[pingPongReason] : t("ticket.edits.pingPongCleared"),
        }),
      )
    if (assigneesChanged) {
      const added = assignees.filter((a) => !serverAssignees.some((s) => s.userId === a.userId)).map((a) => a.name)
      const removed = serverAssignees.filter((s) => !assignees.some((a) => a.userId === s.userId)).map((s) => s.name)
      const parts = [...added.map((n) => `+${n}`), ...removed.map((n) => `−${n}`)]
      const primary = assignees.find((a) => a.isPrimary)
      if (primary && primary.userId !== serverAssignees.find((a) => a.isPrimary)?.userId && parts.length === 0)
        parts.push(t("ticket.edits.primary", { name: primary.name }))
      summary.push(t("ticket.edits.assignees", { changes: parts.join(", ") }))
    }
    if (observersChanged) {
      const added = observers.filter((o) => !serverObservers.some((s) => s.userId === o.userId)).map((o) => `+${o.name}`)
      const removed = serverObservers.filter((s) => !observers.some((o) => o.userId === s.userId)).map((s) => `−${s.name}`)
      summary.push(t("ticket.edits.observers", { changes: [...added, ...removed].join(", ") }))
    }
  }

  /** 바뀐 것만 담은 저장 요청. */
  const buildRequest = (): UpdateTicketRequest => {
    const body: UpdateTicketRequest = {}
    if (statusChanged) {
      body.status = status
      if (statusReason.trim()) body.statusReason = statusReason.trim()
    }
    if (pingPongChanged && status === "InProgress") {
      body.updatePingPongReason = true
      body.pingPongReason = pingPongReason
    }
    if (assigneesChanged) body.assignees = assignees.map((a) => ({ userId: a.userId, isPrimary: a.isPrimary }))
    if (assigneesChanged || observersChanged) body.observers = observers.map((o) => ({ userId: o.userId }))
    if (systemChanged) body.systemId = systemId
    if (categoryChanged) body.categoryId = categoryId
    return body
  }

  // ---- 편집 동작 ----
  const setStatus = (next: TicketStatus) => update({ status: next, statusReason: next === "Reopened" ? statusReason : "" })
  const setStatusReason = (reason: string) => update({ statusReason: reason })
  const setPingPongReason = (next: PingPongReason | null) => update({ pingPongReason: next })
  const setSystemId = (id: number) => update({ systemId: id })
  const setCategoryId = (id: number) => update({ categoryId: id })

  const addAssignee = (userId: number, name: string) => {
    if (assignees.some((a) => a.userId === userId)) return
    update({
      assignees: [...assignees, { userId, name, isPrimary: assignees.length === 0 }],
      // 담당자가 되면 참조자에서는 빠진다(서버 규칙과 같게 화면에도 바로 반영).
      observers: observers.filter((o) => o.userId !== userId),
    })
  }
  const removeAssignee = (userId: number) => {
    const removed = assignees.find((a) => a.userId === userId)
    const rest = assignees.filter((a) => a.userId !== userId)
    // 대표를 빼면 남은 첫 사람이 대표(서버도 같은 규칙).
    if (removed?.isPrimary && rest.length > 0) rest[0] = { ...rest[0], isPrimary: true }
    update({ assignees: rest })
  }
  const addObserver = (userId: number, name: string) => {
    if (observers.some((o) => o.userId === userId) || assignees.some((a) => a.userId === userId)) return
    update({ observers: [...observers, { userId, name }] })
  }
  const removeObserver = (userId: number) => update({ observers: observers.filter((o) => o.userId !== userId) })

  return {
    status,
    statusReason,
    pingPongReason,
    assignees,
    observers,
    systemId,
    categoryId,
    changed: {
      status: statusChanged,
      pingPong: pingPongChanged,
      assignees: assigneesChanged,
      observers: observersChanged,
      system: systemChanged,
      category: categoryChanged,
    },
    isDirty,
    blocker,
    summary,
    buildRequest,
    reset,
    setStatus,
    setStatusReason,
    setPingPongReason,
    setSystemId,
    setCategoryId,
    addAssignee,
    removeAssignee,
    addObserver,
    removeObserver,
  }
}

export type TicketEdits = ReturnType<typeof useTicketEdits>
