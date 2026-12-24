import { useRef, useState, type KeyboardEvent } from "react"
import { useQueryClient } from "@tanstack/react-query"
import { toast } from "sonner"
import { LoaderCircleIcon } from "lucide-react"
import { Button } from "@/components/ui/button"
import { Textarea } from "@/components/ui/textarea"
import { useCreateCommentMutation } from "./api"
import { ApiError } from "@/shared/api/client"
import { toPickedUser, USER_SEARCH_DEBOUNCE_MS, useUserSearchQuery } from "@/features/users/api"
import type { PickedUser, UserSearchItemDto } from "@/features/users/types"
import { useDebounced } from "@/shared/lib/useDebounced"
import type { AssigneeDto } from "@/features/assignees/types"
import { cn } from "@/lib/utils"
import { LengthCounter } from "@/shared/components/LengthCounter"
import { INPUT_LIMITS, tooLongMessage } from "@/shared/lib/inputLimits"
import { t } from "@/shared/i18n"

/** 자주 쓰는 답변(누르면 입력창에 넣는다). 문구는 화면 언어를 따른다. */
const MACROS = [
  { icon: "👋", key: "greeting" },
  { icon: "📎", key: "moreInfo" },
  { icon: "✅", key: "done" },
] as const

/** 멘션 자동완성 한 줄. 검색 결과(item)면 고를 때 ITSM 사용자로 바꾼다(아직 없으면 서버가 만듦). */
interface MentionCandidate {
  key: string
  name: string
  department: string
  user?: PickedUser
  item?: UserSearchItemDto
}

const MAX_CANDIDATES = 8

function escapeRegExp(s: string) {
  return s.replace(/[.*+?^${}()|[\]\\]/g, "\\$&")
}

/**
 * 본문에 "@이름"이 남아 있는 사람만 멘션으로 보낸다(넣었다가 지운 멘션은 빠짐).
 * 이름 바로 뒤가 글자·숫자면 다른 사람 이름의 앞부분이므로 치지 않는다("@김진"과 "@김진운").
 */
function extractMentionedUserIds(text: string, pool: PickedUser[]): number[] {
  const found = new Set<number>()
  for (const user of pool) {
    if (new RegExp(`@${escapeRegExp(user.name)}(?![\\p{L}\\p{N}])`, "u").test(text)) found.add(user.id)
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
  const [activeMention, setActiveMention] = useState(0)
  // 공개 댓글에서 검색으로 고른 사람들 — 보낼 때 본문에 "@이름"이 남아 있는지 본다.
  const [pickedMentions, setPickedMentions] = useState<PickedUser[]>([])
  const [pickingMention, setPickingMention] = useState(false)
  const textareaRef = useRef<HTMLTextAreaElement>(null)
  const createComment = useCreateCommentMutation(ticketId)
  const queryClient = useQueryClient()

  const assigneePool: PickedUser[] = assignees.map((a) => ({ id: a.userId, name: a.name, department: a.department }))
  // 내부 메모는 이 티켓 담당자만(서버 규칙), 공개 댓글은 회사 디렉터리에서 누구나.
  const mentionPool = mode === "internal" ? assigneePool : [...assigneePool, ...pickedMentions]

  const query = mentionQuery?.trim() ?? ""
  const searchTerm = useDebounced(mode === "comment" ? query : "", USER_SEARCH_DEBOUNCE_MS)
  const search = useUserSearchQuery(searchTerm)

  const fromUsers = (users: PickedUser[]): MentionCandidate[] =>
    users.map((u) => ({ key: `u${u.id}`, name: u.name, department: u.department, user: u }))

  let mentionCandidates: MentionCandidate[] = []
  if (mentionQuery !== null) {
    if (mode === "internal" || query === "") {
      // "@"만 쳤을 때는 이 티켓 담당자를 먼저 보여 준다(공개 댓글도).
      mentionCandidates = fromUsers(assigneePool.filter((u) => u.name.includes(query)))
    } else if (searchTerm) {
      mentionCandidates = (search.data ?? []).map((r) => ({
        key: r.entraObjectId ?? `u${r.userId}`,
        name: r.name,
        department: r.department,
        item: r,
      }))
    }
    mentionCandidates = mentionCandidates.slice(0, MAX_CANDIDATES)
  }
  const mentionSearching = mode === "comment" && query !== "" && (query !== searchTerm || search.isFetching)
  const showMentionList = mentionQuery !== null && (mentionCandidates.length > 0 || mentionSearching)

  const handleTextChange = (value: string) => {
    setText(value)
    const cursor = textareaRef.current?.selectionStart ?? value.length
    const upToCursor = value.slice(0, cursor)
    const match = /@([^\s@]*)$/.exec(upToCursor)
    setMentionQuery(match ? match[1] : null)
    setActiveMention(0)
  }

  const insertMention = async (candidate: MentionCandidate) => {
    if (pickingMention) return
    let user = candidate.user
    if (!user && candidate.item) {
      setPickingMention(true)
      try {
        user = await toPickedUser(candidate.item, queryClient)
      } catch (err) {
        toast.error(err instanceof ApiError ? err.message : t("users.addFailed"))
        return
      } finally {
        setPickingMention(false)
      }
    }
    if (!user) return
    const picked = user
    if (mode === "comment") {
      setPickedMentions((prev) => (prev.some((u) => u.id === picked.id) ? prev : [...prev, picked]))
    }
    const el = textareaRef.current
    const cursor = el?.selectionStart ?? text.length
    const upToCursor = text.slice(0, cursor).replace(/@([^\s@]*)$/, () => `@${picked.name} `)
    setText(upToCursor + text.slice(cursor))
    setMentionQuery(null)
    requestAnimationFrame(() => {
      el?.focus()
      el?.setSelectionRange(upToCursor.length, upToCursor.length)
    })
  }

  const handleKeyDown = (e: KeyboardEvent<HTMLTextAreaElement>) => {
    if (mentionQuery === null) return
    if (e.key === "Escape") {
      e.preventDefault()
      setMentionQuery(null)
      return
    }
    if (mentionCandidates.length === 0) return
    if (e.key === "ArrowDown") {
      e.preventDefault()
      setActiveMention((i) => (i + 1) % mentionCandidates.length)
    } else if (e.key === "ArrowUp") {
      e.preventDefault()
      setActiveMention((i) => (i - 1 + mentionCandidates.length) % mentionCandidates.length)
    } else if (e.key === "Enter" || e.key === "Tab") {
      e.preventDefault()
      const c = mentionCandidates[Math.min(activeMention, mentionCandidates.length - 1)]
      if (c) void insertMention(c)
    }
  }

  const insertMacro = (macroText: string) => {
    setText((prev) => (prev ? `${prev}\n${macroText}` : macroText))
  }

  const handleSubmit = () => {
    const body = text.trim()
    if (!body) return
    const tooLong = tooLongMessage(t("comments.bodyLabel"), body, INPUT_LIMITS.comment)
    if (tooLong) {
      toast.error(tooLong)
      return
    }
    createComment.mutate(
      {
        body,
        isInternal: mode === "internal",
        mentionedUserIds: extractMentionedUserIds(body, mentionPool),
      },
      {
        onSuccess: () => {
          setText("")
          setPickedMentions([])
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
          onKeyDown={handleKeyDown}
          onBlur={() => setTimeout(() => setMentionQuery(null), 150)}
          placeholder={
            mode === "internal"
              ? t("comments.internalPlaceholder")
              : t("comments.publicPlaceholder")
          }
          className="min-h-[70px] bg-card text-[12.5px]"
        />
        {showMentionList && (
          <div className="absolute top-full left-0 z-10 mt-1 w-64 rounded-md border border-border bg-popover p-1 shadow-md">
            {mentionCandidates.length === 0 ? (
              <div className="flex items-center gap-1.5 px-2 py-1 text-xs text-muted-foreground">
                <LoaderCircleIcon className="size-3 animate-spin" />
                {t("users.searching")}
              </div>
            ) : (
              mentionCandidates.map((c, i) => (
                <button
                  key={c.key}
                  type="button"
                  disabled={pickingMention}
                  // 글 입력칸의 포커스를 뺏지 않게(onBlur로 목록이 닫히지 않게)
                  onMouseDown={(e) => e.preventDefault()}
                  onMouseEnter={() => setActiveMention(i)}
                  onClick={() => void insertMention(c)}
                  className={cn(
                    "block w-full truncate rounded px-2 py-1 text-left text-xs",
                    i === activeMention && "bg-accent",
                  )}
                >
                  {c.name} {c.department && <span className="text-muted-foreground">· {c.department}</span>}
                </button>
              ))
            )}
          </div>
        )}
      </div>

      <LengthCounter value={text} max={INPUT_LIMITS.comment} />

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
