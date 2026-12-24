import { useState, type KeyboardEvent } from "react"
import { toast } from "sonner"
import { LoaderCircleIcon } from "lucide-react"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { isWebLink, MAX_NAME_LENGTH, MAX_URL_LENGTH } from "./links"
import type { AddAttachmentRequest } from "./types"
import { t } from "@/shared/i18n"

/**
 * 링크 + 표시 이름 입력칸. 상세 모달(바로 저장)과 새 티켓 작성(목록에 담아 두기)이 함께 쓴다.
 * 새 티켓 화면은 이미 <form> 안이라 form을 겹칠 수 없어서 div로 두고 Enter를 직접 처리한다.
 */
export function AttachmentLinkForm({
  onAdd,
  onCancel,
  onDraftChange,
  pending = false,
}: {
  onAdd: (request: AddAttachmentRequest) => void
  onCancel: () => void
  /** 아직 "추가"하지 않은 주소가 입력돼 있는지 */
  onDraftChange?: (hasDraft: boolean) => void
  pending?: boolean
}) {
  const [url, setUrl] = useState("")
  const [name, setName] = useState("")

  const submit = () => {
    if (pending || !url.trim()) return
    if (!isWebLink(url)) {
      toast.error(t("attachments.invalidUrl"))
      return
    }
    onAdd({ url: url.trim(), name: name.trim() || undefined })
  }

  const onKeyDown = (e: KeyboardEvent) => {
    // 한글 조합 중 Enter는 글자 확정이라 무시한다.
    if (e.key !== "Enter" || e.nativeEvent.isComposing) return
    e.preventDefault()
    submit()
  }

  return (
    <div className="mb-2 space-y-2 rounded-lg border border-border p-3">
      <Input
        autoFocus
        inputMode="url"
        value={url}
        onChange={(e) => {
          setUrl(e.target.value)
          onDraftChange?.(e.target.value.trim().length > 0)
        }}
        onKeyDown={onKeyDown}
        placeholder={t("attachments.urlPlaceholder")}
        aria-label={t("attachments.urlLabel")}
        maxLength={MAX_URL_LENGTH}
      />
      <Input
        value={name}
        onChange={(e) => setName(e.target.value)}
        onKeyDown={onKeyDown}
        placeholder={t("attachments.namePlaceholder")}
        aria-label={t("attachments.nameLabel")}
        maxLength={MAX_NAME_LENGTH}
      />
      <div className="flex items-center justify-between gap-3">
        <p className="text-[11px] text-muted-foreground">{t("attachments.accessHint")}</p>
        <div className="flex shrink-0 gap-1.5">
          <Button type="button" variant="ghost" size="sm" onClick={onCancel} disabled={pending}>
            {t("common.cancel")}
          </Button>
          <Button type="button" size="sm" onClick={submit} disabled={!url.trim() || pending}>
            {pending && <LoaderCircleIcon className="animate-spin" />}
            {pending ? t("attachments.adding") : t("attachments.add")}
          </Button>
        </div>
      </div>
    </div>
  )
}
