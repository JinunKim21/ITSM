import { useRef, useState, type DragEvent } from "react"
import { toast } from "sonner"
import {
  FileArchiveIcon,
  FileIcon,
  FileImageIcon,
  FileSpreadsheetIcon,
  FileTextIcon,
  LoaderCircleIcon,
  PaperclipIcon,
  Trash2Icon,
  UploadIcon,
} from "lucide-react"
import { Button } from "@/components/ui/button"
import { cn } from "@/lib/utils"
import { ApiError } from "@/shared/api/client"
import { useConfirm } from "@/shared/components/confirm/useConfirm"
import { formatFileSize, formatRelativeTime, formatDateTime } from "@/shared/lib/format"
import { SectionLabel } from "@/features/tickets/detailLayout"
import { attachmentDownloadUrl, useDeleteAttachmentMutation, useUploadAttachmentsMutation } from "./api"
import type { AttachmentDto } from "./types"

/** 서버 AttachmentRules.MaxFilesPerUpload와 같은 값(넘으면 서버도 거절). */
const MAX_FILES_PER_UPLOAD = 10

function iconFor(a: AttachmentDto) {
  const type = a.contentType
  const ext = a.fileName.split(".").pop()?.toLowerCase() ?? ""
  if (type.startsWith("image/")) return FileImageIcon
  if (["zip", "7z", "rar", "gz", "tar"].includes(ext)) return FileArchiveIcon
  if (["xlsx", "xls", "csv"].includes(ext)) return FileSpreadsheetIcon
  if (type.startsWith("text/") || ["pdf", "doc", "docx", "log", "md"].includes(ext)) return FileTextIcon
  return FileIcon
}

/**
 * 상세 모달의 첨부파일 섹션. 파일을 고르거나 끌어다 놓으면 바로 올라간다(하단 "저장" 버튼과 별개 — 댓글 "등록"처럼).
 * 누구나 올리고 내려받을 수 있고, 삭제는 올린 사람·이 티켓 담당자·관리자만(서버가 canDelete로 알려줌).
 */
export function AttachmentSection({ ticketId, attachments }: { ticketId: number; attachments: AttachmentDto[] }) {
  const inputRef = useRef<HTMLInputElement>(null)
  const [dragging, setDragging] = useState(false)
  const upload = useUploadAttachmentsMutation(ticketId)
  const remove = useDeleteAttachmentMutation(ticketId)
  const confirm = useConfirm()

  const send = (list: FileList | null) => {
    const files = list ? Array.from(list) : []
    if (files.length === 0 || upload.isPending) return
    if (files.length > MAX_FILES_PER_UPLOAD) {
      toast.error(`한 번에 ${MAX_FILES_PER_UPLOAD}개까지 올릴 수 있어요.`)
      return
    }
    upload.mutate(files, {
      onSuccess: () => toast.success(files.length === 1 ? `"${files[0].name}"을(를) 올렸어요.` : `파일 ${files.length}개를 올렸어요.`),
      onError: (err) => toast.error(err instanceof ApiError ? err.message : "파일을 올리지 못했어요."),
    })
  }

  const handleDelete = async (a: AttachmentDto) => {
    const ok = await confirm({
      title: "첨부파일을 삭제할까요?",
      description: `${a.fileName}\n삭제하면 되돌릴 수 없어요.`,
      confirmText: "삭제",
      destructive: true,
    })
    if (!ok) return
    remove.mutate(a.id, {
      onSuccess: () => toast.success("첨부파일을 삭제했어요."),
      onError: (err) => toast.error(err instanceof ApiError ? err.message : "삭제하지 못했어요."),
    })
  }

  const onDragOver = (e: DragEvent) => {
    if (!e.dataTransfer.types.includes("Files")) return
    e.preventDefault()
    setDragging(true)
  }
  const onDrop = (e: DragEvent) => {
    e.preventDefault()
    setDragging(false)
    send(e.dataTransfer.files)
  }

  return (
    <div
      onDragOver={onDragOver}
      onDragLeave={(e) => {
        // 자식 요소로 옮겨 갈 때도 dragleave가 와서, 섹션 밖으로 나갈 때만 끈다.
        if (!e.currentTarget.contains(e.relatedTarget as Node | null)) setDragging(false)
      }}
      onDrop={onDrop}
    >
      <div className="flex items-center justify-between">
        <SectionLabel>
          첨부파일{attachments.length > 0 && <span className="ml-1 tracking-normal">{attachments.length}</span>}
        </SectionLabel>
        <Button
          variant="ghost"
          size="xs"
          className="-mt-2 text-muted-foreground"
          onClick={() => inputRef.current?.click()}
          disabled={upload.isPending}
        >
          {upload.isPending ? <LoaderCircleIcon className="animate-spin" /> : <UploadIcon />}
          {upload.isPending ? "올리는 중..." : "파일 올리기"}
        </Button>
        <input
          ref={inputRef}
          type="file"
          multiple
          className="hidden"
          onChange={(e) => {
            send(e.target.files)
            e.target.value = "" // 같은 파일을 다시 골라도 onChange가 오도록
          }}
        />
      </div>

      <div
        className={cn(
          "rounded-lg border border-dashed border-border transition-colors",
          dragging && "border-primary bg-primary/5",
        )}
      >
        {attachments.length === 0 ? (
          <button
            type="button"
            onClick={() => inputRef.current?.click()}
            className="flex w-full items-center justify-center gap-2 px-4 py-4 text-xs text-muted-foreground hover:text-foreground"
          >
            <PaperclipIcon className="size-3.5" />
            {dragging ? "여기에 놓으면 올라가요" : "파일을 끌어다 놓거나 눌러서 고르세요"}
          </button>
        ) : (
          <ul className="divide-y divide-border">
            {attachments.map((a) => {
              const Icon = iconFor(a)
              return (
                <li key={a.id} className="group flex items-center gap-3 px-3 py-2">
                  <Icon className="size-4 shrink-0 text-muted-foreground" />
                  <div className="min-w-0 flex-1">
                    <a
                      href={attachmentDownloadUrl(ticketId, a.id)}
                      download={a.fileName}
                      className="block truncate text-[13px] font-medium text-foreground hover:underline"
                      title={`${a.fileName} 내려받기`}
                    >
                      {a.fileName}
                    </a>
                    <div className="text-[11px] text-muted-foreground" title={formatDateTime(a.uploadedAt)}>
                      {formatFileSize(a.sizeBytes)} · {a.uploadedByName} · {formatRelativeTime(a.uploadedAt)}
                    </div>
                  </div>
                  {a.canDelete && (
                    <Button
                      variant="ghost"
                      size="icon-xs"
                      className="text-muted-foreground opacity-0 group-hover:opacity-100 focus-visible:opacity-100 hover:text-destructive"
                      onClick={() => void handleDelete(a)}
                      disabled={remove.isPending}
                      aria-label={`${a.fileName} 삭제`}
                    >
                      <Trash2Icon />
                    </Button>
                  )}
                </li>
              )
            })}
            {dragging && (
              <li className="px-3 py-2 text-center text-xs text-primary">여기에 놓으면 올라가요</li>
            )}
          </ul>
        )}
      </div>
    </div>
  )
}
