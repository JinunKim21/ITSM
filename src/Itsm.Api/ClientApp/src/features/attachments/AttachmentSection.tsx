import { useState } from "react"
import { toast } from "sonner"
import { ExternalLinkIcon, LinkIcon, PlusIcon, Trash2Icon } from "lucide-react"
import { Button } from "@/components/ui/button"
import { ApiError } from "@/shared/api/client"
import { useConfirm } from "@/shared/components/confirm/useConfirm"
import { formatRelativeTime, formatDateTime } from "@/shared/lib/format"
import { SectionLabel } from "@/features/tickets/detailLayout"
import { useAddAttachmentMutation, useDeleteAttachmentMutation } from "./api"
import { AttachmentLinkForm } from "./AttachmentLinkForm"
import { hostOf } from "./links"
import type { AddAttachmentRequest, AttachmentDto } from "./types"
import { t } from "@/shared/i18n"

/**
 * 상세 모달의 첨부 링크 섹션. 파일은 ITSM에 올리지 않고 SharePoint 등에 둔 파일의 링크만 받는다.
 * 추가하면 바로 저장된다(하단 "저장" 버튼과 별개 — 댓글 "등록"처럼).
 * 누구나 추가할 수 있고, 삭제는 추가한 사람·이 티켓 담당자·관리자만(서버가 canDelete로 알려줌).
 */
export function AttachmentSection({
  ticketId,
  attachments,
  readOnly = false,
}: {
  ticketId: number
  attachments: AttachmentDto[]
  /** 종료된 티켓 — 링크를 열 수만 있고 추가·삭제는 못 한다(삭제 버튼은 서버의 canDelete=false로 숨겨짐). */
  readOnly?: boolean
}) {
  const [formOpen, setOpen] = useState(false)
  const open = formOpen && !readOnly
  const add = useAddAttachmentMutation(ticketId)
  const remove = useDeleteAttachmentMutation(ticketId)
  const confirm = useConfirm()

  const handleAdd = (request: AddAttachmentRequest) =>
    add.mutate(request, {
      onSuccess: () => {
        toast.success(t("attachments.added"))
        setOpen(false)
      },
      onError: (err) => toast.error(err instanceof ApiError ? err.message : t("attachments.addFailed")),
    })

  const handleDelete = async (a: AttachmentDto) => {
    const ok = await confirm({
      title: t("attachments.deleteTitle"),
      description: t("attachments.deleteDescription", { name: a.name }),
      confirmText: t("common.delete"),
      destructive: true,
    })
    if (!ok) return
    remove.mutate(a.id, {
      onSuccess: () => toast.success(t("attachments.deleted")),
      onError: (err) => toast.error(err instanceof ApiError ? err.message : t("attachments.deleteFailed")),
    })
  }

  return (
    <div>
      <div className="flex items-center justify-between">
        <SectionLabel>
          {t("attachments.label")}
          {attachments.length > 0 && <span className="ml-1 tracking-normal">{attachments.length}</span>}
        </SectionLabel>
        {!open && !readOnly && (
          <Button variant="ghost" size="xs" className="-mt-2 text-muted-foreground" onClick={() => setOpen(true)}>
            <PlusIcon />
            {t("attachments.add")}
          </Button>
        )}
      </div>

      {open && <AttachmentLinkForm onAdd={handleAdd} onCancel={() => setOpen(false)} pending={add.isPending} />}

      {attachments.length === 0 ? (
        readOnly ? (
          <p className="text-xs text-muted-foreground">{t("attachments.none")}</p>
        ) : !open && (
          <button
            type="button"
            onClick={() => setOpen(true)}
            className="flex w-full items-center justify-center gap-2 rounded-lg border border-dashed border-border px-4 py-4 text-xs text-muted-foreground hover:text-foreground"
          >
            <LinkIcon className="size-3.5" />
            {t("attachments.emptyHint")}
          </button>
        )
      ) : (
        <ul className="divide-y divide-border rounded-lg border border-border">
          {attachments.map((a) => (
            <li key={a.id} className="group flex items-center gap-3 px-3 py-2">
              <LinkIcon className="size-4 shrink-0 text-muted-foreground" />
              <div className="min-w-0 flex-1">
                <a
                  href={a.url}
                  target="_blank"
                  rel="noopener noreferrer"
                  className="flex items-center gap-1 text-[13px] font-medium text-foreground hover:underline"
                  title={a.url}
                >
                  <span className="truncate">{a.name}</span>
                  <ExternalLinkIcon className="size-3 shrink-0 text-muted-foreground" />
                </a>
                <div className="truncate text-[11px] text-muted-foreground" title={formatDateTime(a.addedAt)}>
                  {hostOf(a.url)} · {a.addedByName} · {formatRelativeTime(a.addedAt)}
                </div>
              </div>
              {a.canDelete && (
                <Button
                  variant="ghost"
                  size="icon-xs"
                  className="text-muted-foreground opacity-0 group-hover:opacity-100 focus-visible:opacity-100 hover:text-destructive"
                  onClick={() => void handleDelete(a)}
                  disabled={remove.isPending}
                  aria-label={t("attachments.deleteLabel", { name: a.name })}
                >
                  <Trash2Icon />
                </Button>
              )}
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
