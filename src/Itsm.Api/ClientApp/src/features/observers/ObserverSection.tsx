import { toast } from "sonner"
import { useAddObserverMutation, useRemoveObserverMutation } from "./api"
import { ApiError } from "@/shared/api/client"
import { ObserverPicker } from "./ObserverPicker"
import type { AssigneeDto } from "@/features/assignees/types"
import type { ObserverDto } from "./types"

/**
 * 상세 모달의 참조자 섹션 — ObserverPicker를 서버 mutation에 연결.
 * 담당자로 이미 지정된 사람은 후보에서 제외한다(서버도 409로 막음).
 */
export function ObserverSection({
  ticketId,
  observers,
  assignees,
}: {
  ticketId: number
  observers: ObserverDto[]
  assignees: AssigneeDto[]
}) {
  const addObserver = useAddObserverMutation(ticketId)
  const removeObserver = useRemoveObserverMutation(ticketId)

  const onError = (fallback: string) => (err: unknown) =>
    toast.error(err instanceof ApiError ? err.message : fallback)

  return (
    <div>
      <div className="mb-2 text-[11px] font-bold tracking-wide text-muted-foreground uppercase">참조자</div>
      <ObserverPicker
        observers={observers}
        excludeUserIds={assignees.map((a) => a.userId)}
        onAdd={(userId) => addObserver.mutate({ userId }, { onError: onError("참조자 추가에 실패했어요.") })}
        onRemove={(userId) => removeObserver.mutate(userId, { onError: onError("참조 해제에 실패했어요.") })}
      />
    </div>
  )
}
