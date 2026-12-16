import { useCallback, useMemo, useRef, useState, type ReactNode } from "react"
import {
  AlertDialog,
  AlertDialogCancel,
  AlertDialogContent,
  AlertDialogDescription,
  AlertDialogFooter,
  AlertDialogHeader,
  AlertDialogTitle,
} from "@/components/ui/alert-dialog"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { ConfirmContext, type ConfirmApi, type ConfirmOptions, type PromptOptions } from "./useConfirm"
import { t } from "@/shared/i18n"

type Request =
  | { kind: "confirm"; options: ConfirmOptions; resolve: (ok: boolean) => void }
  | { kind: "prompt"; options: PromptOptions; resolve: (value: string | null) => void }

/** useConfirm()/usePrompt()가 띄우는 창을 그린다. 한 번에 하나만 열린다(이미 열려 있으면 앞의 것은 취소로 끝냄). */
export function ConfirmProvider({ children }: { children: ReactNode }) {
  const [request, setRequest] = useState<Request | null>(null)
  const [open, setOpen] = useState(false)
  const [value, setValue] = useState("")
  const current = useRef<Request | null>(null)

  const finish = useCallback((ok: boolean, text?: string) => {
    const req = current.current
    if (!req) return
    current.current = null
    if (req.kind === "confirm") req.resolve(ok)
    else req.resolve(ok ? (text ?? "").trim() : null)
    // request는 닫히는 애니메이션 동안 내용을 유지하려고 남겨 둔다.
    setOpen(false)
  }, [])

  const show = useCallback(
    (req: Request) => {
      finish(false)
      current.current = req
      setValue(req.kind === "prompt" ? (req.options.defaultValue ?? "") : "")
      setRequest(req)
      setOpen(true)
    },
    [finish],
  )

  const api = useMemo<ConfirmApi>(
    () => ({
      confirm: (options) => new Promise<boolean>((resolve) => show({ kind: "confirm", options, resolve })),
      prompt: (options) => new Promise<string | null>((resolve) => show({ kind: "prompt", options, resolve })),
    }),
    [show],
  )

  const options = request?.options
  const isPrompt = request?.kind === "prompt"
  const destructive = request?.kind === "confirm" && request.options.destructive
  const canConfirm = !isPrompt || value.trim().length > 0

  return (
    <ConfirmContext.Provider value={api}>
      {children}
      <AlertDialog open={open} onOpenChange={(o) => !o && finish(false)}>
        <AlertDialogContent
          onOpenAutoFocus={(e) => {
            // 입력 창이면 입력칸에, 확인 창이면 Radix 기본(취소 버튼)에 포커스
            if (isPrompt) {
              e.preventDefault()
              const input = document.getElementById("confirm-prompt-input") as HTMLInputElement | null
              input?.focus()
              input?.select()
            }
          }}
        >
          <form
            className="grid gap-4"
            onSubmit={(e) => {
              e.preventDefault()
              if (canConfirm) finish(true, value)
            }}
          >
            <AlertDialogHeader>
              <AlertDialogTitle>{options?.title}</AlertDialogTitle>
              {options?.description ? (
                <AlertDialogDescription className="whitespace-pre-line">{options.description}</AlertDialogDescription>
              ) : (
                <AlertDialogDescription className="sr-only">{options?.title}</AlertDialogDescription>
              )}
            </AlertDialogHeader>

            {isPrompt && (
              <div className="grid gap-1.5">
                {request.options.label && <Label htmlFor="confirm-prompt-input">{request.options.label}</Label>}
                <Input
                  id="confirm-prompt-input"
                  value={value}
                  placeholder={request.options.placeholder}
                  maxLength={request.options.maxLength}
                  onChange={(e) => setValue(e.target.value)}
                />
              </div>
            )}

            <AlertDialogFooter>
              <AlertDialogCancel type="button">{options?.cancelText ?? t("common.cancel")}</AlertDialogCancel>
              {/* AlertDialogAction은 누르면 무조건 닫혀서, 빈 입력 막기·Enter 제출을 위해 일반 submit 버튼을 쓴다 */}
              <Button type="submit" variant={destructive ? "destructive" : "default"} disabled={!canConfirm}>
                {options?.confirmText ?? t("common.confirm")}
              </Button>
            </AlertDialogFooter>
          </form>
        </AlertDialogContent>
      </AlertDialog>
    </ConfirmContext.Provider>
  )
}
