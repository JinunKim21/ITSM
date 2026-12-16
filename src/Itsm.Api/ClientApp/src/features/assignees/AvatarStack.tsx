import { Avatar, AvatarFallback } from "@/components/ui/avatar"
import { Tooltip, TooltipContent, TooltipTrigger } from "@/components/ui/tooltip"
import { avatarColor, initials } from "@/shared/lib/format"
import type { AssigneeDto } from "./types"
import { t } from "@/shared/i18n"

/** 게시판 목록 셀의 담당자 아바타. 대표 담당자만 아바타로 보여주고 나머지는 "+N" 숫자로 (design-tokens.md 3절 표). */
export function AvatarStack({
  primaryAssignee,
  assigneeCount,
}: {
  primaryAssignee: AssigneeDto | null
  assigneeCount: number
}) {
  if (!primaryAssignee || assigneeCount === 0) {
    return <span className="text-xs text-muted-foreground">{t("assignees.unassigned")}</span>
  }

  const extra = assigneeCount - 1

  return (
    <div className="flex items-center">
      <Tooltip>
        <TooltipTrigger asChild>
          <Avatar size="sm" className="border-2 border-card">
            <AvatarFallback
              style={{ backgroundColor: avatarColor(primaryAssignee.name), color: "#0B1116" }}
              className="font-mono text-[10px] font-bold"
            >
              {initials(primaryAssignee.name)}
            </AvatarFallback>
          </Avatar>
        </TooltipTrigger>
        <TooltipContent>
          {primaryAssignee.name} · {primaryAssignee.department} {t("assignees.primarySuffix")}
        </TooltipContent>
      </Tooltip>
      {extra > 0 && (
        <div className="-ml-2 flex size-6 items-center justify-center rounded-full border-2 border-card bg-muted font-mono text-[10px] text-muted-foreground">
          +{extra}
        </div>
      )}
    </div>
  )
}
