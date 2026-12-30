import { RotateCwIcon } from "lucide-react"
import { Button } from "@/components/ui/button"
import { t } from "@/shared/i18n"

/** 앱 전체 ErrorBoundary의 화면(main.tsx). 라우터·Provider 바깥에서 그려지므로 그것들을 쓰지 않는다. */
export function AppErrorPage({ errorId }: { errorId: string }) {
  return (
    <div role="alert" className="flex min-h-screen items-center justify-center bg-background p-6">
      <div className="w-full max-w-sm rounded-xl border border-border bg-card p-8 text-center shadow-sm">
        <h1 className="font-display text-lg font-bold tracking-tight text-foreground">{t("errors.app.title")}</h1>
        <p className="mt-2 text-sm text-muted-foreground">{t("errors.app.description")}</p>
        <p className="mt-3 font-mono text-xs text-muted-foreground">{t("errors.errorId", { id: errorId })}</p>
        <div className="mt-6 flex gap-2">
          {/* 특정 주소에서만 나는 오류면 새로고침해도 그대로라 첫 화면으로 나가는 길도 둔다 */}
          <Button asChild variant="outline" className="flex-1">
            <a href="/">{t("errors.app.home")}</a>
          </Button>
          <Button className="flex-1" onClick={() => window.location.reload()}>
            <RotateCwIcon className="size-4" />
            {t("errors.app.reload")}
          </Button>
        </div>
      </div>
    </div>
  )
}
