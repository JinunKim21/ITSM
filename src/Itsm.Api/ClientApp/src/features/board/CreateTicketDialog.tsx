import { useState, type FormEvent } from "react"
import { toast } from "sonner"
import { useAppDispatch } from "@/app/hooks"
import { openTicketDrawer } from "@/app/uiSlice"
import { Button } from "@/components/ui/button"
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  DialogTrigger,
} from "@/components/ui/dialog"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { Textarea } from "@/components/ui/textarea"
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select"
import { useCreateTicketMutation } from "@/api/tickets"
import { ApiError } from "@/api/client"
import { MOCK_USERS } from "@/api/mockUsers"
import { PRIORITY_META, TYPE_META } from "@/lib/statusMeta"
import { ObserverPicker, type ObserverPickerItem } from "@/components/domain/ObserverPicker"
import type { TicketPriority, TicketType } from "@/api/types"
import { PlusIcon } from "lucide-react"

const TYPE_OPTIONS: TicketType[] = ["Hardware", "Account", "Software", "Network"]
const PRIORITY_OPTIONS: TicketPriority[] = ["Normal", "Urgent"]

interface FormState {
  title: string
  description: string
  requesterId: string
  type: TicketType | ""
  priority: TicketPriority | ""
  observers: ObserverPickerItem[]
}

const EMPTY_FORM: FormState = {
  title: "",
  description: "",
  requesterId: "",
  type: "",
  priority: "",
  observers: [],
}

/**
 * "새 티켓" 생성 모달. 상세 드로어(Sheet)와 UI 패턴이 겹치지 않도록 Dialog로 구분했다.
 * createdByUserId는 옵션 필드(DTO상 int?)라 별도 입력을 만들지 않았다 — 생략하면 서버가
 * RequesterId로 대체하도록 이미 구현돼 있음(CLAUDE.md 결정 기록 참고).
 */
export function CreateTicketDialog() {
  const [open, setOpen] = useState(false)
  const [form, setForm] = useState<FormState>(EMPTY_FORM)
  const dispatch = useAppDispatch()
  const createTicket = useCreateTicketMutation()

  const isValid =
    form.title.trim().length > 0 &&
    form.description.trim().length > 0 &&
    form.requesterId !== "" &&
    form.type !== "" &&
    form.priority !== ""

  const resetAndClose = () => {
    setForm(EMPTY_FORM)
    setOpen(false)
  }

  const handleSubmit = (e: FormEvent) => {
    e.preventDefault()
    if (!isValid) return

    createTicket.mutate(
      {
        title: form.title.trim(),
        description: form.description.trim(),
        requesterId: Number(form.requesterId),
        type: form.type as TicketType,
        priority: form.priority as TicketPriority,
        observers: form.observers.map(({ userId, role }) => ({ userId, role })),
      },
      {
        onSuccess: (detail) => {
          toast.success(`${detail.ticketNumber} 티켓이 생성됐어요.`)
          // 생성 직후 새 티켓 상세를 바로 확인할 수 있도록 상세 드로어를 자동으로 연다.
          dispatch(openTicketDrawer(detail.id))
          resetAndClose()
        },
        onError: (err) => {
          toast.error(err instanceof ApiError ? err.message : "티켓 생성에 실패했어요.")
        },
      },
    )
  }

  return (
    <Dialog open={open} onOpenChange={(next) => (next ? setOpen(true) : resetAndClose())}>
      <DialogTrigger asChild>
        <Button size="sm">
          <PlusIcon className="size-4" />
          새 티켓
        </Button>
      </DialogTrigger>
      <DialogContent className="sm:max-w-md">
        <form onSubmit={handleSubmit} className="flex flex-col gap-4">
          <DialogHeader>
            <DialogTitle>새 티켓 만들기</DialogTitle>
            <DialogDescription>요청 내용을 입력하면 새 티켓이 접수됩니다.</DialogDescription>
          </DialogHeader>

          <div className="flex flex-col gap-1.5">
            <Label htmlFor="ticket-title">제목</Label>
            <Input
              id="ticket-title"
              value={form.title}
              onChange={(e) => setForm((f) => ({ ...f, title: e.target.value }))}
              placeholder="예: 노트북 화면이 안 켜져요"
              required
            />
          </div>

          <div className="flex flex-col gap-1.5">
            <Label htmlFor="ticket-description">상세 설명</Label>
            <Textarea
              id="ticket-description"
              value={form.description}
              onChange={(e) => setForm((f) => ({ ...f, description: e.target.value }))}
              placeholder="증상, 발생 시점, 영향 범위 등을 적어주세요."
              rows={4}
              required
            />
          </div>

          <div className="flex flex-col gap-1.5">
            <Label htmlFor="ticket-requester">요청자</Label>
            <Select
              value={form.requesterId}
              onValueChange={(v) => setForm((f) => ({ ...f, requesterId: v }))}
            >
              <SelectTrigger id="ticket-requester" className="w-full">
                <SelectValue placeholder="요청자를 선택하세요" />
              </SelectTrigger>
              <SelectContent>
                {MOCK_USERS.map((u) => (
                  <SelectItem key={u.id} value={String(u.id)}>
                    {u.name} · {u.department}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>

          <div className="grid grid-cols-2 gap-3">
            <div className="flex flex-col gap-1.5">
              <Label htmlFor="ticket-type">유형</Label>
              <Select value={form.type} onValueChange={(v) => setForm((f) => ({ ...f, type: v as TicketType }))}>
                <SelectTrigger id="ticket-type" className="w-full">
                  <SelectValue placeholder="유형 선택" />
                </SelectTrigger>
                <SelectContent>
                  {TYPE_OPTIONS.map((t) => (
                    <SelectItem key={t} value={t}>
                      {TYPE_META[t]}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
            </div>

            <div className="flex flex-col gap-1.5">
              <Label htmlFor="ticket-priority">우선순위</Label>
              <Select
                value={form.priority}
                onValueChange={(v) => setForm((f) => ({ ...f, priority: v as TicketPriority }))}
              >
                <SelectTrigger id="ticket-priority" className="w-full">
                  <SelectValue placeholder="우선순위 선택" />
                </SelectTrigger>
                <SelectContent>
                  {PRIORITY_OPTIONS.map((p) => (
                    <SelectItem key={p} value={p}>
                      {PRIORITY_META[p].label}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
            </div>
          </div>

          <div className="flex flex-col gap-1.5">
            <Label>
              참조자 <span className="font-normal text-muted-foreground">(선택)</span>
            </Label>
            <ObserverPicker
              observers={form.observers}
              onAdd={(userId, role) => {
                const user = MOCK_USERS.find((u) => u.id === userId)
                if (!user) return
                setForm((f) => ({ ...f, observers: [...f.observers, { userId, name: user.name, role }] }))
              }}
              onChangeRole={(userId, role) =>
                setForm((f) => ({
                  ...f,
                  observers: f.observers.map((o) => (o.userId === userId ? { ...o, role } : o)),
                }))
              }
              onRemove={(userId) =>
                setForm((f) => ({ ...f, observers: f.observers.filter((o) => o.userId !== userId) }))
              }
            />
          </div>

          <DialogFooter>
            <Button type="button" variant="outline" onClick={resetAndClose}>
              취소
            </Button>
            <Button type="submit" disabled={!isValid || createTicket.isPending}>
              {createTicket.isPending ? "생성 중..." : "티켓 생성"}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
