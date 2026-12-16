import { ChangedMark } from "@/features/tickets/detailLayout"
import { MOCK_USERS } from "@/shared/api/mockUsers"
import { AssigneePicker, type AssigneePickerItem } from "./AssigneePicker"
import { t } from "@/shared/i18n"

/**
 * 상세 모달의 담당자 섹션. 고르는 즉시 서버에 보내지 않고 "저장 전 변경"(useTicketEdits)에 담는다 —
 * 실제 저장은 상세 모달 하단의 "저장" 버튼이 PATCH /api/tickets/{id}로 한 번에 한다.
 */
export function AssigneeSection({
  assignees,
  changed,
  onAdd,
  onRemove,
}: {
  assignees: AssigneePickerItem[]
  changed: boolean
  onAdd: (userId: number, name: string) => void
  onRemove: (userId: number) => void
}) {
  return (
    <div>
      <div className="mb-2 text-[11px] font-bold tracking-wide text-muted-foreground uppercase">
        {t("assignees.label")}
        <ChangedMark show={changed} />
      </div>
      <AssigneePicker
        assignees={assignees}
        onAdd={(userId) => onAdd(userId, MOCK_USERS.find((u) => u.id === userId)?.name ?? String(userId))}
        onRemove={onRemove}
      />
    </div>
  )
}
