import { toast } from "sonner"
import { useAddObserverMutation, useRemoveObserverMutation } from "@/api/tickets"
import { ApiError } from "@/api/client"
import { ObserverPicker } from "@/components/domain/ObserverPicker"
import type { AssigneeDto, ObserverDto } from "@/api/types"

/**
 * 상세 드로어의 참조자(CC/Supervisor) 섹션 — ObserverPicker를 서버 mutation에 연결.
 * 담당자로 이미 지정된 사람은 후보에서 제외한다(서버도 409로 막음).
 * 역할 변경은 같은 userId로 POST(서버 upsert).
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
        onAdd={(userId, role) =>
          addObserver.mutate({ userId, role }, { onError: onError("참조자 추가에 실패했어요.") })
        }
        onChangeRole={(userId, role) =>
          addObserver.mutate({ userId, role }, { onError: onError("참조 역할 변경에 실패했어요.") })
        }
        onRemove={(userId) => removeObserver.mutate(userId, { onError: onError("참조 해제에 실패했어요.") })}
      />
    </div>
  )
}
