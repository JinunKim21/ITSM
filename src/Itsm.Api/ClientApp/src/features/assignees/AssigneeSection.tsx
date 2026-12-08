import { toast } from "sonner"
import { useAddAssigneeMutation, useRemoveAssigneeMutation } from "./api"
import { ApiError } from "@/shared/api/client"
import { AssigneePicker } from "./AssigneePicker"
import type { AssigneeDto } from "./types"

/** 상세 모달의 담당자 섹션 — AssigneePicker를 서버 mutation에 연결. */
export function AssigneeSection({ ticketId, assignees }: { ticketId: number; assignees: AssigneeDto[] }) {
  const addAssignee = useAddAssigneeMutation(ticketId)
  const removeAssignee = useRemoveAssigneeMutation(ticketId)

  const onError = (fallback: string) => (err: unknown) =>
    toast.error(err instanceof ApiError ? err.message : fallback)

  return (
    <div>
      <div className="mb-2 text-[11px] font-bold tracking-wide text-muted-foreground uppercase">
        담당자 (다중 지정)
      </div>
      <AssigneePicker
        assignees={assignees}
        onAdd={(userId) =>
          addAssignee.mutate(
            { userId, isPrimary: assignees.length === 0 },
            { onError: onError("담당자 추가에 실패했어요.") },
          )
        }
        onRemove={(userId) => removeAssignee.mutate(userId, { onError: onError("담당자 해제에 실패했어요.") })}
      />
    </div>
  )
}
