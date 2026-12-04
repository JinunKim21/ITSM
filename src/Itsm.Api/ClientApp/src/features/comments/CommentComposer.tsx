import { useMemo, useRef, useState } from "react"
import { toast } from "sonner"
import { Button } from "@/components/ui/button"
import { Textarea } from "@/components/ui/textarea"
import { useCreateCommentMutation } from "./api"
import { ApiError } from "@/shared/api/client"
import { CURRENT_USER_ID, MOCK_USERS } from "@/shared/api/mockUsers"
import { cn } from "@/lib/utils"

const MACROS = [
  { icon: "👋", text: "안녕하세요, 확인 후 회신드리겠습니다." },
  { icon: "📎", text: "추가 정보가 필요합니다. 스크린샷을 첨부해주시겠어요?" },
  { icon: "✅", text: "조치가 완료되었습니다. 정상 동작하는지 확인 부탁드립니다." },
]

/** "@이름" 토큰을 텍스트에서 뽑아 MOCK_USERS와 이름이 정확히 일치하는 사용자 id로 변환.
 * TODO(임시): 실제 사용자 검색 API가 생기면 이 부분을 서버 검색으로 교체해야 한다. */
function extractMentionedUserIds(text: string): number[] {
  const names = MOCK_USERS.map((u) => u.name)
  const found = new Set<number>()
  for (const user of MOCK_USERS) {
    if (text.includes(`@${user.name}`)) found.add(user.id)
  }
  void names
  return Array.from(found)
}

export function CommentComposer({ ticketId }: { ticketId: number }) {
  const [mode, setMode] = useState<"comment" | "internal">("comment")
  const [text, setText] = useState("")
  const [mentionQuery, setMentionQuery] = useState<string | null>(null)
  const textareaRef = useRef<HTMLTextAreaElement>(null)
  const createComment = useCreateCommentMutation(ticketId)

  const mentionCandidates = useMemo(() => {
    if (mentionQuery === null) return []
    return MOCK_USERS.filter((u) => u.name.includes(mentionQuery)).slice(0, 5)
  }, [mentionQuery])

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
        authorId: CURRENT_USER_ID,
        body,
        isInternal: mode === "internal",
        mentionedUserIds: extractMentionedUserIds(body),
      },
      {
        onSuccess: () => {
          setText("")
          toast.success(mode === "comment" ? "댓글을 등록했어요." : "내부 메모를 저장했어요.")
        },
        onError: (err) => toast.error(err instanceof ApiError ? err.message : "댓글 등록에 실패했어요."),
      },
    )
  }

  return (
    <div className="mt-4 rounded-[10px] border border-border bg-secondary p-3">
      <div className="mb-2.5 flex w-fit gap-0.5 rounded-md bg-muted p-0.5">
        <button
          type="button"
          onClick={() => setMode("comment")}
          className={cn(
            "rounded px-3 py-1.5 text-[11.5px] font-bold text-muted-foreground",
            mode === "comment" && "bg-card text-foreground",
          )}
        >
          공개 댓글
        </button>
        <button
          type="button"
          onClick={() => setMode("internal")}
          className={cn(
            "rounded px-3 py-1.5 text-[11.5px] font-bold text-muted-foreground",
            mode === "internal" && "bg-card text-status-pingpong",
          )}
        >
          내부 메모
        </button>
      </div>

      <div className="relative">
        <Textarea
          ref={textareaRef}
          value={text}
          onChange={(e) => handleTextChange(e.target.value)}
          placeholder="댓글을 입력하세요. @이름 으로 담당자를 멘션할 수 있어요"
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
            key={m.text}
            type="button"
            onClick={() => insertMacro(m.text)}
            className="rounded-full border border-border bg-muted px-2.5 py-1 text-[11px] text-muted-foreground hover:border-priority-normal hover:text-foreground"
          >
            {m.icon} {m.text.slice(0, 10)}…
          </button>
        ))}
      </div>

      <div className="mt-2.5 flex items-center justify-between">
        <span className="text-[10.5px] text-muted-foreground">
          {mode === "comment" ? "요청자에게 공개로 표시돼요" : "팀 내부에서만 보여요 (요청자는 볼 수 없음)"}
        </span>
        <Button size="sm" onClick={handleSubmit} disabled={!text.trim() || createComment.isPending}>
          등록
        </Button>
      </div>
    </div>
  )
}
