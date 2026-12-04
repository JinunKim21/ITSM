import { toast } from "sonner"
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from "@/components/ui/dropdown-menu"
import { Avatar, AvatarFallback } from "@/components/ui/avatar"
import { Tooltip, TooltipContent, TooltipTrigger } from "@/components/ui/tooltip"
import { useAddAssigneeMutation, useRemoveAssigneeMutation } from "./api"
import { ApiError } from "@/shared/api/client"
import { MOCK_USERS } from "@/shared/api/mockUsers"
import { avatarColor, initials } from "@/shared/lib/format"
import type { AssigneeDto } from "./types"
import { PlusIcon, StarIcon, XIcon } from "lucide-react"

export function AssigneeSection({ ticketId, assignees }: { ticketId: number; assignees: AssigneeDto[] }) {
  const addAssignee = useAddAssigneeMutation(ticketId)
  const removeAssignee = useRemoveAssigneeMutation(ticketId)

  const candidates = MOCK_USERS.filter((u) => !assignees.some((a) => a.userId === u.id))

  return (
    <div>
      <div className="mb-2 text-[11px] font-bold tracking-wide text-muted-foreground uppercase">
        담당자 (다중 지정)
      </div>
      <div className="flex flex-wrap items-center gap-2">
        {assignees.map((a) => (
          <div
            key={a.userId}
            className="flex items-center gap-1.5 rounded-full border border-border bg-secondary py-1 pr-2.5 pl-1 text-xs"
          >
            <Avatar size="sm" className="size-5">
              <AvatarFallback
                style={{ backgroundColor: avatarColor(a.name), color: "#0B1116" }}
                className="text-[9px] font-bold"
              >
                {initials(a.name)}
              </AvatarFallback>
            </Avatar>
            <span className="font-medium text-foreground">{a.name}</span>
            {a.isPrimary && (
              <Tooltip>
                <TooltipTrigger asChild>
                  <StarIcon className="size-3 fill-priority-normal text-priority-normal" />
                </TooltipTrigger>
                <TooltipContent>대표 담당자</TooltipContent>
              </Tooltip>
            )}
            <button
              type="button"
              className="text-muted-foreground hover:text-destructive"
              onClick={() =>
                removeAssignee.mutate(a.userId, {
                  onError: (err) => toast.error(err instanceof ApiError ? err.message : "담당자 해제에 실패했어요."),
                })
              }
              aria-label={`${a.name} 담당자 해제`}
            >
              <XIcon className="size-3" />
            </button>
          </div>
        ))}

        <DropdownMenu>
          <DropdownMenuTrigger asChild>
            <button
              type="button"
              className="flex size-6 items-center justify-center rounded-full border border-dashed border-border text-muted-foreground hover:border-primary hover:text-primary"
              aria-label="담당자 추가"
            >
              <PlusIcon className="size-3.5" />
            </button>
          </DropdownMenuTrigger>
          <DropdownMenuContent>
            {candidates.length === 0 && <div className="px-2 py-1.5 text-xs text-muted-foreground">추가할 후보가 없어요</div>}
            {candidates.map((u) => (
              <DropdownMenuItem
                key={u.id}
                onSelect={() =>
                  addAssignee.mutate(
                    { userId: u.id, isPrimary: assignees.length === 0 },
                    {
                      onError: (err) =>
                        toast.error(err instanceof ApiError ? err.message : "담당자 추가에 실패했어요."),
                    },
                  )
                }
              >
                {u.name} · {u.department}
              </DropdownMenuItem>
            ))}
          </DropdownMenuContent>
        </DropdownMenu>
      </div>
    </div>
  )
}
