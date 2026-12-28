import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select"
import { cn } from "@/lib/utils"
import { t } from "@/shared/i18n"
import type { ClassificationItemDto } from "./types"

/**
 * 시스템 또는 카테고리 하나를 고르는 드롭다운(새 티켓·상세 모달 공용).
 * 사용 중인 항목만 고를 수 있다. 단, 지금 값이 "사용 안 함"이 된 항목이면 그 값은 목록에 남겨 보여준다
 * (기존 티켓은 그대로 둘 수 있음 — 서버도 지금 값 그대로면 검사하지 않는다).
 */
export function ClassificationSelect({
  id,
  items,
  value,
  onChange,
  placeholder,
  className,
  disabled,
}: {
  id?: string
  items: ClassificationItemDto[] | undefined
  value: number | null
  onChange: (id: number) => void
  placeholder?: string
  className?: string
  disabled?: boolean
}) {
  const options = (items ?? []).filter((i) => i.isActive || i.id === value)

  return (
    <Select value={value == null ? "" : String(value)} onValueChange={(v) => onChange(Number(v))} disabled={disabled}>
      <SelectTrigger id={id} size="sm" className={cn("w-full", className)}>
        <SelectValue placeholder={placeholder ?? t("ticket.new.select")} />
      </SelectTrigger>
      <SelectContent>
        {options.map((i) => (
          <SelectItem key={i.id} value={String(i.id)}>
            {i.name}
            {!i.isActive && <span className="text-muted-foreground"> ({t("common.notInUse")})</span>}
          </SelectItem>
        ))}
      </SelectContent>
    </Select>
  )
}
