import { UserAvatar } from "@/shared/components/UserAvatar"
import { UserSearchPopover } from "@/features/users/UserSearchPopover"
import type { PickedUser } from "@/features/users/types"
import { PlusIcon, XIcon } from "lucide-react"
import { t } from "@/shared/i18n"

export interface ObserverPickerItem {
  userId: number
  name: string
}

/**
 * 참조자 칩 목록 + 추가 메뉴. 상태를 갖지 않는 표시용 컴포넌트로,
 * 상세 모달(서버 mutation)과 새 티켓 폼(로컬 state) 양쪽에서 재사용한다.
 */
export function ObserverPicker({
  observers,
  excludeUserIds = [],
  onAdd,
  onRemove,
  readOnly = false,
}: {
  observers: ObserverPickerItem[]
  /** 후보에서 뺄 사용자(예: 담당자). 이미 참조자인 사람은 자동으로 빠진다. */
  excludeUserIds?: number[]
  onAdd: (user: PickedUser) => void
  onRemove: (userId: number) => void
  /** 종료된 티켓 — 목록만 보여주고 추가·해제 버튼은 숨긴다. */
  readOnly?: boolean
}) {
  return (
    <div className="flex flex-wrap items-center gap-2">
      {observers.map((o) => (
        <div
          key={o.userId}
          className="flex items-center gap-1.5 rounded-full border border-border bg-secondary py-1 pr-2.5 pl-1 text-xs"
        >
          <UserAvatar userId={o.userId} name={o.name} className="size-5" fallbackClassName="text-[9px]" />
          <span className="font-medium text-foreground">{o.name}</span>
          {!readOnly && (
            <button
              type="button"
              className="text-muted-foreground hover:text-destructive"
              onClick={() => onRemove(o.userId)}
              aria-label={t("observers.remove", { name: o.name })}
            >
              <XIcon className="size-3" />
            </button>
          )}
        </div>
      ))}

      {readOnly && observers.length === 0 && <span className="text-xs text-muted-foreground">—</span>}
      {!readOnly && (
        <UserSearchPopover excludeUserIds={[...excludeUserIds, ...observers.map((o) => o.userId)]} onPick={onAdd}>
          <button
            type="button"
            className="flex size-6 items-center justify-center rounded-full border border-dashed border-border text-muted-foreground hover:border-primary hover:text-primary"
            aria-label={t("observers.add")}
          >
            <PlusIcon className="size-3.5" />
          </button>
        </UserSearchPopover>
      )}
    </div>
  )
}
