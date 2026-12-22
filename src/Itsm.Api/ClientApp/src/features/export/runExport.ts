import { toast } from "sonner"
import { ApiError } from "@/shared/api/client"
import { t } from "@/shared/i18n"

/** 내보내기 실행 + 진행 토스트(만드는 중 → 완료/실패). 티켓이 많으면 몇 초 걸릴 수 있어서 진행 중임을 보여 준다. */
export async function runExport(download: () => Promise<void>): Promise<void> {
  const id = toast.loading(t("export.preparing"))
  try {
    await download()
    toast.success(t("export.done"), { id })
  } catch (err) {
    toast.error(err instanceof ApiError ? err.message : t("export.failed"), { id })
  }
}
