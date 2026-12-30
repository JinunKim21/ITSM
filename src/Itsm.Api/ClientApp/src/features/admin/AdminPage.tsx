import { Link, useSearchParams } from "react-router-dom"
import { Button } from "@/components/ui/button"
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/components/ui/tabs"
import { useMeQuery } from "@/features/me/api"
import { ArrowLeftIcon } from "lucide-react"
import { SlaPolicyPanel } from "./SlaPolicyPanel"
import { ClassificationPanel } from "./ClassificationPanel"
import { HolidayPanel } from "./HolidayPanel"
import { AppSettingsPanel } from "./AppSettingsPanel"
import { AdminUsersPanel } from "./AdminUsersPanel"
import { ChangeLogPanel } from "./ChangeLogPanel"
import { t } from "@/shared/i18n"

// 관리자 페이지(/admin). 탭은 ?tab=으로 URL에 남겨 새로고침·링크 공유 시 유지한다.
// 화면에서 관리자 여부로 막는 것은 안내용이고, 실제 권한 확인은 서버([AdminOnly] → 403)가 한다.

const TABS = ["sla", "holidays", "classification", "settings", "admins", "logs"] as const

type TabId = (typeof TABS)[number]

export function AdminPage() {
  const meQuery = useMeQuery()
  const [params, setParams] = useSearchParams()
  const tab: TabId = TABS.some((id) => id === params.get("tab")) ? (params.get("tab") as TabId) : "sla"

  return (
    <div className="mx-auto max-w-[1360px] px-7 pt-5 pb-20">
      <div className="mb-5 flex items-center gap-3">
        <Button variant="ghost" size="sm" asChild>
          <Link to="/">
            <ArrowLeftIcon className="size-4" />
            {t("admin.back")}
          </Link>
        </Button>
        <h1 className="font-display text-lg font-bold tracking-tight text-foreground">{t("admin.title")}</h1>
      </div>

      {meQuery.isLoading && <p className="text-sm text-muted-foreground">{t("common.loading")}</p>}

      {meQuery.data && !meQuery.data.isAdmin && (
        <div className="rounded-[10px] border border-border bg-card px-4 py-14 text-center text-sm text-muted-foreground">
          {t("admin.adminOnly")}
        </div>
      )}

      {meQuery.data?.isAdmin && (
        // 탭 막대는 위에 가로로 한 줄, 내용은 그 아래 전체 폭으로(게시판 SavedViewTabs와 같은 밑줄 탭 모양).
        <Tabs value={tab} onValueChange={(v) => setParams({ tab: v }, { replace: true })} className="flex-col gap-0">
          <TabsList
            variant="line"
            className="mb-5 h-auto! w-full justify-start gap-0 rounded-none border-b border-border p-0"
          >
            {TABS.map((id) => (
              <TabsTrigger
                key={id}
                value={id}
                className="-mb-px h-auto flex-none rounded-none border-0 border-b-2 border-transparent px-4 py-2.5 text-[13px] font-semibold text-muted-foreground after:hidden hover:text-foreground data-[state=active]:border-primary data-[state=active]:text-foreground"
              >
                {t(`admin.tabs.${id}`)}
              </TabsTrigger>
            ))}
          </TabsList>
          <TabsContent value="sla">
            <SlaPolicyPanel />
          </TabsContent>
          <TabsContent value="holidays">
            <HolidayPanel />
          </TabsContent>
          <TabsContent value="classification">
            <ClassificationPanel />
          </TabsContent>
          <TabsContent value="settings">
            <AppSettingsPanel />
          </TabsContent>
          <TabsContent value="admins">
            <AdminUsersPanel />
          </TabsContent>
          <TabsContent value="logs">
            <ChangeLogPanel />
          </TabsContent>
        </Tabs>
      )}
    </div>
  )
}
