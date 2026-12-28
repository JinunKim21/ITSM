import { ChangedMark } from "@/features/tickets/detailLayout"
import { ObserverPicker, type ObserverPickerItem } from "./ObserverPicker"
import { t } from "@/shared/i18n"

/**
 * 상세 모달의 참조자 섹션. 고르는 즉시 서버에 보내지 않고 "저장 전 변경"(useTicketEdits)에 담는다.
 * 담당자(저장 전 변경 포함)는 후보에서 제외한다(서버도 담당자를 참조자로 넣지 않음).
 */
export function ObserverSection({
  observers,
  assigneeUserIds,
  changed,
  onAdd,
  onRemove,
  readOnly,
}: {
  observers: ObserverPickerItem[]
  assigneeUserIds: number[]
  changed: boolean
  onAdd: (userId: number, name: string) => void
  onRemove: (userId: number) => void
  readOnly?: boolean
}) {
  return (
    <div>
      <div className="mb-2 text-[11px] font-bold tracking-wide text-muted-foreground uppercase">
        {t("observers.label")}
        <ChangedMark show={changed} />
      </div>
      <ObserverPicker
        observers={observers}
        excludeUserIds={assigneeUserIds}
        onAdd={(user) => onAdd(user.id, user.name)}
        onRemove={onRemove}
        readOnly={readOnly}
      />
    </div>
  )
}
