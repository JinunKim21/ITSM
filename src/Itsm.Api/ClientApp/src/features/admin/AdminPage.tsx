import { Link, useSearchParams } from "react-router-dom"
import { Button } from "@/components/ui/button"
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/components/ui/tabs"
import { useMeQuery } from "@/features/me/api"
import { ArrowLeftIcon } from "lucide-react"
import { SlaPolicyPanel } from "./SlaPolicyPanel"
import { AppSettingsPanel } from "./AppSettingsPanel"
import { AdminUsersPanel } from "./AdminUsersPanel"
import { ChangeLogPanel } from "./ChangeLogPanel"

// 관리자 페이지(/admin). 탭은 ?tab=으로 URL에 남겨 새로고침·링크 공유 시 유지한다.
// 화면에서 관리자 여부로 막는 것은 안내용이고, 실제 권한 확인은 서버([AdminOnly] → 403)가 한다.

const TABS = [
  { id: "sla", label: "SLA 정책" },
  { id: "settings", label: "일반 설정" },
  { id: "admins", label: "관리자" },
  { id: "logs", label: "변경 이력" },
] as const

type TabId = (typeof TABS)[number]["id"]

export function AdminPage() {
  const meQuery = useMeQuery()
  const [params, setParams] = useSearchParams()
  const tab: TabId = TABS.some((t) => t.id === params.get("tab")) ? (params.get("tab") as TabId) : "sla"

  return (
    <div className="mx-auto max-w-[1360px] px-7 pt-5 pb-20">
      <div className="mb-5 flex items-center gap-3">
        <Button variant="ghost" size="sm" asChild>
          <Link to="/">
            <ArrowLeftIcon className="size-4" />
            게시판
          </Link>
        </Button>
        <h1 className="font-display text-lg font-bold tracking-tight text-foreground">관리자 설정</h1>
      </div>

      {meQuery.isLoading && <p className="text-sm text-muted-foreground">불러오는 중...</p>}

      {meQuery.data && !meQuery.data.isAdmin && (
        <div className="rounded-[10px] border border-border bg-card px-4 py-14 text-center text-sm text-muted-foreground">
          관리자만 볼 수 있는 페이지입니다. 권한이 필요하면 기존 관리자에게 요청하세요.
        </div>
      )}

      {meQuery.data?.isAdmin && (
        // 탭 막대는 위에 가로로 한 줄, 내용은 그 아래 전체 폭으로(게시판 SavedViewTabs와 같은 밑줄 탭 모양).
        <Tabs value={tab} onValueChange={(v) => setParams({ tab: v }, { replace: true })} className="flex-col gap-0">
          <TabsList
            variant="line"
            className="mb-5 h-auto! w-full justify-start gap-0 rounded-none border-b border-border p-0"
          >
            {TABS.map((t) => (
              <TabsTrigger
                key={t.id}
                value={t.id}
                className="-mb-px h-auto flex-none rounded-none border-0 border-b-2 border-transparent px-4 py-2.5 text-[13px] font-semibold text-muted-foreground after:hidden hover:text-foreground data-[state=active]:border-primary data-[state=active]:text-foreground"
              >
                {t.label}
              </TabsTrigger>
            ))}
          </TabsList>
          <TabsContent value="sla">
            <SlaPolicyPanel />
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
