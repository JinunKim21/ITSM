import { LogInIcon } from "lucide-react"
import { Button } from "@/components/ui/button"
import { t } from "@/shared/i18n"

// 로그아웃 후 돌아오는 화면 — 백엔드 Features/Auth/AuthController.Logout이 여기로 보낸다.
// /api/me 등 API를 부르지 않는다: 부르면 401 → 곧바로 Microsoft 로그인으로 가 버려 로그아웃된 걸 볼 수 없다.
// 언어는 이 PC에 저장된 언어(localStorage) 그대로.
export function SignedOutPage() {
  return (
    <div className="flex min-h-screen items-center justify-center bg-background p-6">
      <div className="w-full max-w-sm rounded-xl border border-border bg-card p-8 text-center shadow-sm">
        <div className="mx-auto mb-5 flex size-10 items-center justify-center rounded-lg bg-gradient-to-br from-primary to-priority-normal font-mono text-sm font-bold text-white">
          IT
        </div>
        <h1 className="font-display text-lg font-bold tracking-tight text-foreground">{t("auth.signedOut.title")}</h1>
        <p className="mt-2 text-sm text-muted-foreground">{t("auth.signedOut.description")}</p>
        <Button asChild className="mt-6 w-full">
          {/* 일반 링크(전체 페이지 이동) — 서버가 Entra 로그인으로 보낸 뒤 첫 화면으로 돌아온다 */}
          <a href="/api/auth/login?returnUrl=%2F">
            <LogInIcon className="size-4" />
            {t("auth.signedOut.signInAgain")}
          </a>
        </Button>
      </div>
    </div>
  )
}
