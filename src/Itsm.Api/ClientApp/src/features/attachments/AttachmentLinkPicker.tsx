import { useState } from "react"
import { LinkIcon, PlusIcon, Trash2Icon } from "lucide-react"
import { Button } from "@/components/ui/button"
import { AttachmentLinkForm } from "./AttachmentLinkForm"
import { hostOf } from "./links"
import type { AddAttachmentRequest } from "./types"
import { t } from "@/shared/i18n"

/** 새 티켓 작성 화면의 첨부 링크 — 화면에만 담아 두고 티켓을 만들 때 함께 보낸다. */
export function AttachmentLinkPicker({
  links,
  onChange,
  onDraftChange,
}: {
  links: AddAttachmentRequest[]
  onChange: (links: AddAttachmentRequest[]) => void
  onDraftChange: (hasDraft: boolean) => void
}) {
  const [open, setOpen] = useState(false)

  const close = () => {
    setOpen(false)
    onDraftChange(false)
  }

  return (
    <div>
      {links.length > 0 && (
        <ul className="mb-2 divide-y divide-border rounded-lg border border-border">
          {links.map((link, i) => (
            <li key={i} className="flex items-center gap-3 px-3 py-2">
              <LinkIcon className="size-4 shrink-0 text-muted-foreground" />
              <div className="min-w-0 flex-1" title={link.url}>
                <div className="truncate text-[13px] font-medium text-foreground">{link.name ?? link.url}</div>
                <div className="truncate text-[11px] text-muted-foreground">{hostOf(link.url)}</div>
              </div>
              <Button
                type="button"
                variant="ghost"
                size="icon-xs"
                className="text-muted-foreground hover:text-destructive"
                onClick={() => onChange(links.filter((_, j) => j !== i))}
                aria-label={t("attachments.deleteLabel", { name: link.name ?? link.url })}
              >
                <Trash2Icon />
              </Button>
            </li>
          ))}
        </ul>
      )}
      {open ? (
        <AttachmentLinkForm
          onAdd={(link) => {
            onChange([...links, link])
            close()
          }}
          onCancel={close}
          onDraftChange={onDraftChange}
        />
      ) : (
        <button
          type="button"
          onClick={() => setOpen(true)}
          className="flex w-full items-center justify-center gap-2 rounded-lg border border-dashed border-border px-4 py-3 text-xs text-muted-foreground hover:text-foreground"
        >
          {links.length === 0 ? <LinkIcon className="size-3.5" /> : <PlusIcon className="size-3.5" />}
          {links.length === 0 ? t("attachments.emptyHint") : t("attachments.add")}
        </button>
      )}
    </div>
  )
}
