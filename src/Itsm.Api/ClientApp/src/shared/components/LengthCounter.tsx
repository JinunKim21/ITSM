import { cn } from "@/lib/utils"

/** 글자 수 표시(예: 312 / 300). 제한의 90%부터 보이고, 넘으면 빨간색. */
export function LengthCounter({ value, max }: { value: string; max: number }) {
  const length = value.trim().length
  if (length < max * 0.9) return null
  return (
    <div className={cn("mt-1 text-right text-[11px] text-muted-foreground", length > max && "font-semibold text-destructive")}>
      {length.toLocaleString()} / {max.toLocaleString()}
    </div>
  )
}
