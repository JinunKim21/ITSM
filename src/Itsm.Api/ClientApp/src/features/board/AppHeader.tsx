import { Button } from "@/components/ui/button"
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuLabel,
  DropdownMenuRadioGroup,
  DropdownMenuRadioItem,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from "@/components/ui/dropdown-menu"
import { useAppSelector } from "@/app/hooks"
import { exportTickets } from "@/features/export/api"
import { runExport } from "@/features/export/runExport"
import { logout } from "@/shared/api/client"
import { useNavigate } from "react-router-dom"
import { UserAvatar } from "@/shared/components/UserAvatar"
import { useChangeLanguage, useMeQuery } from "@/features/me/api"
import { getLanguage, LANGUAGE_NAMES, SUPPORTED_LANGUAGES, t, type Language } from "@/shared/i18n"
import { ChevronDownIcon, LogOutIcon, PlusIcon, SettingsIcon } from "lucide-react"
import { selectBoardQuery } from "./boardSlice"

export function AppHeader() {
  const navigate = useNavigate()
  // 내보내기는 게시판에서 지금 보이는 조건 그대로(페이지·"더 보기" 제한 없이 전부)
  const boardQuery = useAppSelector(selectBoardQuery)
  const me = useMeQuery().data
  const changeLanguage = useChangeLanguage()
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
              {/*        
        <Button
          variant="ghost"
          size="sm"
          onClick={() => toast.info(t("header.teamsTodo"))}
        >
          <MessageSquareIcon className="size-4" />
          {t("header.addToTeams")}
        </Button>
              */}
        <DropdownMenu>
          <DropdownMenuTrigger asChild>
            <Button variant="outline" size="sm">
              {t("header.export")}
              <ChevronDownIcon className="size-3.5" />
            </Button>
          </DropdownMenuTrigger>
          <DropdownMenuContent align="end">
            <DropdownMenuLabel className="text-xs font-normal text-muted-foreground">{t("header.exportHint")}</DropdownMenuLabel>
            <DropdownMenuItem onSelect={() => void runExport(() => exportTickets("xlsx", boardQuery))}>
              Excel (.xlsx)
            </DropdownMenuItem>
            <DropdownMenuItem onSelect={() => void runExport(() => exportTickets("csv", boardQuery))}>
              CSV
            </DropdownMenuItem>
          </DropdownMenuContent>
        </DropdownMenu>

        <Button size="sm" onClick={() => navigate("/tickets/new")}>
          <PlusIcon className="size-4" />
          {t("header.newTicket")}
        </Button>

        {me && (
          <div className="border-l border-border pl-3">
            <DropdownMenu>
              <DropdownMenuTrigger asChild>
                <Button variant="ghost" size="sm" className="gap-2 px-1.5 text-xs" title={me.email}>
                  <UserAvatar userId={me.id} name={me.name} className="size-6" fallbackClassName="text-[10px]" />
                  <span className="font-medium text-foreground">{me.name}</span>
                  <ChevronDownIcon className="size-3.5 text-muted-foreground" />
                </Button>
              </DropdownMenuTrigger>
              <DropdownMenuContent align="end" className="w-auto min-w-56 max-w-[calc(100vw-1rem)]">
                <div className="px-2 py-1.5 text-xs break-all text-muted-foreground">{me.email}</div>
                <DropdownMenuSeparator />
                <DropdownMenuLabel className="text-xs font-normal text-muted-foreground">{t("header.language")}</DropdownMenuLabel>
                <DropdownMenuRadioGroup value={getLanguage()} onValueChange={(v) => changeLanguage(v as Language)}>
                  {SUPPORTED_LANGUAGES.map((lng) => (
                    <DropdownMenuRadioItem key={lng} value={lng}>
                      {LANGUAGE_NAMES[lng]}
                    </DropdownMenuRadioItem>
                  ))}
                </DropdownMenuRadioGroup>
                <DropdownMenuSeparator />
                {me.isAdmin && (
                  <DropdownMenuItem onSelect={() => navigate("/admin")}>
                    <SettingsIcon className="size-4" />
                    {t("header.admin")}
                  </DropdownMenuItem>
                )}
                <DropdownMenuItem onSelect={logout}>
                  <LogOutIcon className="size-4" />
                  {t("header.logout")}
                </DropdownMenuItem>
              </DropdownMenuContent>
            </DropdownMenu>
          </div>
        )}
      </div>
    </div>
  )
}
