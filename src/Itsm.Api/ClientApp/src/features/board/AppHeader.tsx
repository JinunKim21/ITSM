import { toast } from "sonner"
import { Button } from "@/components/ui/button"
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from "@/components/ui/dropdown-menu"
import { exportTickets, exportTicketsPowerBi } from "@/features/export/api"
import { ApiError, logout } from "@/shared/api/client"
import { useNavigate } from "react-router-dom"
import { Avatar, AvatarFallback } from "@/components/ui/avatar"
import { useMeQuery } from "@/features/me/api"
import { avatarColor, initials } from "@/shared/lib/format"
import { ChevronDownIcon, LogOutIcon, MessageSquareIcon, PlusIcon, SettingsIcon } from "lucide-react"

/** 스텁 엔드포인트(export 등) 호출 결과를 토스트로 안내. 501이면 "아직 구현되지 않았습니다"로 자연스럽게 표시. */
async function runStub(label: string, fn: () => Promise<unknown>) {
  try {
    await fn()
    toast.success(`${label} 완료`)
  } catch (err) {
    toast.info(err instanceof ApiError ? err.message : `${label}에 실패했어요.`)
  }
}

export function AppHeader() {
  const navigate = useNavigate()
  const me = useMeQuery().data
  return (
    <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
      <div className="flex items-center gap-2.5">
        <div className="flex size-8 items-center justify-center rounded-lg bg-gradient-to-br from-primary to-priority-normal font-mono text-[13px] font-bold text-white">
          IT
        </div>
        <div>
          <h1 className="font-display text-lg font-bold tracking-tight text-foreground">ITSM</h1>
          <span className="font-mono text-[10px] tracking-wide text-muted-foreground">RENEWAL · v2</span>
        </div>
      </div>

      <div className="flex items-center gap-2.5">
        <Button
          variant="ghost"
          size="sm"
          onClick={() => toast.info("Teams 채널 연동은 아직 구현되지 않았습니다. (TODO)")}
        >
          <MessageSquareIcon className="size-4" />
          Teams로 추가
        </Button>

        <DropdownMenu>
          <DropdownMenuTrigger asChild>
            <Button variant="outline" size="sm">
              내보내기
              <ChevronDownIcon className="size-3.5" />
            </Button>
          </DropdownMenuTrigger>
          <DropdownMenuContent align="end">
            <DropdownMenuItem onSelect={() => void runStub("Excel(.xlsx) 내보내기", () => exportTickets("xlsx"))}>
              Excel (.xlsx)
            </DropdownMenuItem>
            <DropdownMenuItem onSelect={() => void runStub("CSV 내보내기", () => exportTickets("csv"))}>
              CSV
            </DropdownMenuItem>
            <DropdownMenuItem onSelect={() => void runStub("Power BI 연결", exportTicketsPowerBi)}>
              Power BI 연결
            </DropdownMenuItem>
          </DropdownMenuContent>
        </DropdownMenu>

        {me?.isAdmin && (
          <Button variant="ghost" size="sm" onClick={() => navigate("/admin")}>
            <SettingsIcon className="size-4" />
            관리자
          </Button>
        )}

        <Button size="sm" onClick={() => navigate("/tickets/new")}>
          <PlusIcon className="size-4" />
          새 티켓
        </Button>

        {me && (
          <div className="border-l border-border pl-3">
            <DropdownMenu>
              <DropdownMenuTrigger asChild>
                <Button variant="ghost" size="sm" className="gap-2 px-1.5 text-xs" title={me.email}>
                  <Avatar size="sm" className="size-6">
                    <AvatarFallback
                      style={{ backgroundColor: avatarColor(me.name), color: "#0B1116" }}
                      className="text-[10px] font-bold"
                    >
                      {initials(me.name)}
                    </AvatarFallback>
                  </Avatar>
                  <span className="font-medium text-foreground">{me.name}</span>
                  <ChevronDownIcon className="size-3.5 text-muted-foreground" />
                </Button>
              </DropdownMenuTrigger>
              <DropdownMenuContent align="end">
                <div className="px-2 py-1.5 text-xs text-muted-foreground">{me.email}</div>
                <DropdownMenuItem onSelect={logout}>
                  <LogOutIcon className="size-4" />
                  로그아웃
                </DropdownMenuItem>
              </DropdownMenuContent>
            </DropdownMenu>
          </div>
        )}
      </div>
    </div>
  )
}
