import { useMemo, useRef, useState } from "react"
import { toast } from "sonner"
import { Button } from "@/components/ui/button"
import { Textarea } from "@/components/ui/textarea"
import { useCreateCommentMutation } from "./api"
import { ApiError } from "@/shared/api/client"
import { MOCK_USERS } from "@/shared/api/mockUsers"
import type { AssigneeDto } from "@/features/assignees/types"
import { cn } from "@/lib/utils"
import { t } from "@/shared/i18n"

/** 자주 쓰는 답변(누르면 입력창에 넣는다). 문구는 화면 언어를 따른다. */
const MACROS = [
  { icon: "👋", key: "greeting" },
  { icon: "📎", key: "moreInfo" },
  { icon: "✅", key: "done" },
] as const

interface MentionUser {
  id: number
  name: string
  department: string
}

/** "@이름" 토큰을 텍스트에서 뽑아 후보 목록과 이름이 정확히 일치하는 사용자 id로 변환.
 * TODO(임시): 실제 사용자 검색 API가 생기면 공개 댓글 후보(MOCK_USERS)를 서버 검색으로 교체해야 한다. */
function extractMentionedUserIds(text: string, pool: MentionUser[]): number[] {
  const found = new Set<number>()
  for (const user of pool) {
    if (text.includes(`@${user.name}`)) found.add(user.id)
  }
  return Array.from(found)
}

/**
 * 댓글 작성창. 내부 메모(= 이 티켓 담당자들끼리의 대화)는 담당자에게만 토글이 보이고,
 * 내부 메모에서는 담당자만 멘션할 수 있다(서버도 같은 규칙으로 403/400).
 */
export function CommentComposer({
  ticketId,
  canWriteInternal,
  assignees,
}: {
  ticketId: number
  canWriteInternal: boolean
  assignees: AssigneeDto[]
}) {
  const [selectedMode, setMode] = useState<"comment" | "internal">("comment")
  // 작성 중 담당자에서 빠지면 내부 메모 토글이 사라지므로 공개 댓글로 돌린다.
  const mode = canWriteInternal ? selectedMode : "comment"
  const [text, setText] = useState("")
  const [mentionQuery, setMentionQuery] = useState<string | null>(null)
  const textareaRef = useRef<HTMLTextAreaElement>(null)
  const createComment = useCreateCommentMutation(ticketId)

  const mentionPool: MentionUser[] = useMemo(
    () =>
      mode === "internal"
        ? assignees.map((a) => ({ id: a.userId, name: a.name, department: a.department }))
        : MOCK_USERS,
    [mode, assignees],
  )

  const mentionCandidates = useMemo(() => {
    if (mentionQuery === null) return []
    return mentionPool.filter((u) => u.name.includes(mentionQuery)).slice(0, 5)
  }, [mentionQuery, mentionPool])

  const handleTextChange = (value: string) => {
    setText(value)
    const cursor = textareaRef.current?.selectionStart ?? value.length
    const upToCursor = value.slice(0, cursor)
    const match = /@([^\s@]*)$/.exec(upToCursor)
    setMentionQuery(match ? match[1] : null)
  }

  const insertMention = (name: string) => {
    const cursor = textareaRef.current?.selectionStart ?? text.length
    const upToCursor = text.slice(0, cursor)
    const replaced = upToCursor.replace(/@([^\s@]*)$/, `@${name} `)
    const next = replaced + text.slice(cursor)
    setText(next)
    setMentionQuery(null)
    textareaRef.current?.focus()
  }

  const insertMacro = (macroText: string) => {
    setText((prev) => (prev ? `${prev}\n${macroText}` : macroText))
  }

  const handleSubmit = () => {
    const body = text.trim()
    if (!body) return
    createComment.mutate(
      {
        body,
        isInternal: mode === "internal",
        mentionedUserIds: extractMentionedUserIds(body, mentionPool),
      },
      {
        onSuccess: () => {
          setText("")
          toast.success(mode === "comment" ? t("comments.posted") : t("comments.notePosted"))
        },
        onError: (err) => toast.error(err instanceof ApiError ? err.message : t("comments.postFailed")),
      },
    )
  }

  return (
    <div className="mt-4 rounded-[10px] border border-border bg-secondary p-3">
      {canWriteInternal && (
      <div className="mb-2.5 flex w-fit gap-0.5 rounded-md bg-muted p-0.5">
        <button
          type="button"
          onClick={() => setMode("comment")}
          className={cn(
            "rounded px-3 py-1.5 text-[11.5px] font-bold text-muted-foreground",
            mode === "comment" && "bg-card text-foreground",
          )}
        >
          {t("comments.publicTab")}
        </button>
        <button
          type="button"
          onClick={() => setMode("internal")}
          className={cn(
            "rounded px-3 py-1.5 text-[11.5px] font-bold text-muted-foreground",
            mode === "internal" && "bg-card text-status-pingpong",
          )}
        >
          {t("comments.internalTab")}
        </button>
      </div>
      )}

      <div className="relative">
        <Textarea
          ref={textareaRef}
          value={text}
          onChange={(e) => handleTextChange(e.target.value)}
          placeholder={
            mode === "internal"
              ? t("comments.internalPlaceholder")
              : t("comments.publicPlaceholder")
          }
          className="min-h-[70px] bg-card text-[12.5px]"
        />
        {mentionCandidates.length > 0 && (
          <div className="absolute top-full left-0 z-10 mt-1 w-48 rounded-md border border-border bg-popover p-1 shadow-md">
            {mentionCandidates.map((u) => (
              <button
                key={u.id}
                type="button"
                onClick={() => insertMention(u.name)}
                className="block w-full rounded px-2 py-1 text-left text-xs hover:bg-accent"
              >
                {u.name} <span className="text-muted-foreground">· {u.department}</span>
              </button>
            ))}
          </div>
        )}
      </div>

      <div className="mt-2.5 flex flex-wrap gap-1.5">
        {MACROS.map((m) => (
          <button
            key={m.key}
            type="button"
            onClick={() => insertMacro(t(`comments.macros.${m.key}`))}
            className="rounded-full border border-border bg-muted px-2.5 py-1 text-[11px] text-muted-foreground hover:border-priority-normal hover:text-foreground"
          >
            {m.icon} {t(`comments.macros.${m.key}`).slice(0, 10)}…
          </button>
        ))}
      </div>

      <div className="mt-2.5 flex items-center justify-between">
        <span className="text-[10.5px] text-muted-foreground">
          {mode === "comment"
            ? t("comments.publicHint")
            : t("comments.internalHint")}
        </span>
        <Button size="sm" onClick={handleSubmit} disabled={!text.trim() || createComment.isPending}>
          {t("comments.submit")}
        </Button>
      </div>
    </div>
  )
}
