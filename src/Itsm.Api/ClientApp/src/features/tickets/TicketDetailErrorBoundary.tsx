import type { ReactNode } from "react"
import { useNavigate, useParams } from "react-router-dom"
import { Button } from "@/components/ui/button"
import { Dialog, DialogContent, DialogDescription, DialogTitle } from "@/components/ui/dialog"
import { ErrorBoundary } from "@/shared/components/ErrorBoundary"
import { t } from "@/shared/i18n"

/** 상세 모달에서 난 오류는 모달 안에서만 안내하고 뒤의 게시판은 그대로 쓸 수 있게 한다. */
export function TicketDetailErrorBoundary({ children }: { children: ReactNode }) {
  const navigate = useNavigate()
  const { id } = useParams<{ id: string }>()

  return (
    <ErrorBoundary
      resetKey={id}
      fallback={({ errorId, retry }) => (
        <Dialog open onOpenChange={(open) => !open && navigate("/")}>
          <DialogContent role="alertdialog" className="sm:max-w-md">
            <DialogTitle>{t("errors.ticket.title")}</DialogTitle>
            <DialogDescription>{t("errors.ticket.description")}</DialogDescription>
            <p className="font-mono text-xs text-muted-foreground">{t("errors.errorId", { id: errorId })}</p>
            <div className="flex justify-end gap-2">
              <Button variant="outline" size="sm" onClick={() => navigate("/")}>
                {t("common.close")}
              </Button>
              <Button size="sm" onClick={retry}>
                {t("errors.ticket.retry")}
              </Button>
            </div>
          </DialogContent>
        </Dialog>
      )}
    >
      {children}
    </ErrorBoundary>
  )
}
