import { toast } from "sonner"
import { useAppDispatch, useAppSelector } from "@/app/hooks"
import { useMeQuery } from "@/features/me/api"
import { useCreateSavedViewMutation, useSavedViewsQuery } from "@/features/saved-views/api"
import { ApiError } from "@/shared/api/client"
import { usePrompt } from "@/shared/components/confirm/useConfirm"
import { applyQuickView, applySavedView, type BoardFilters, type QuickView } from "@/features/board/boardSlice"
import { cn } from "@/lib/utils"
import { PlusIcon } from "lucide-react"

// "+ 뷰 저장"은 현재 필터 조합(BoardFilters)을 JSON으로 직렬화해서 POST /api/saved-views로 저장한다.
// 서버는 FiltersJson을 파싱/검증하지 않고 그대로 저장/반환하기만 하므로(SavedViewDtos.cs 주석 참고),
// 여기서 만든 JSON 형태를 그대로 다시 파싱해서 적용할 수 있는 것도 프론트 책임이다.
const QUICK_VIEWS: { id: QuickView; label: string }[] = [
  { id: "all", label: "전체" },
  { id: "mine", label: "내 담당" },
  { id: "observing", label: "내 참조" },
  { id: "pingpong", label: "핑퐁 지연중" },
  { id: "overdue", label: "SLA 초과" },
]

export function SavedViewTabs() {
  const dispatch = useAppDispatch()
  const board = useAppSelector((s) => s.board)
  const me = useMeQuery().data
  const savedViewsQuery = useSavedViewsQuery()
  const createSavedView = useCreateSavedViewMutation()

  const tabClass = (active: boolean) =>
    cn(
      "cursor-pointer border-b-2 border-transparent px-3 py-2 text-[13px] font-semibold text-muted-foreground transition-colors hover:text-foreground",
      active && "border-primary text-foreground",
    )

  const prompt = usePrompt()

  const handleSaveView = async () => {
    const name = await prompt({
      title: "현재 필터를 뷰로 저장",
      description: "지금 적용된 필터 조합이 탭으로 저장돼요.",
      label: "뷰 이름",
      defaultValue: "내 뷰",
      confirmText: "저장",
      maxLength: 100,
    })
    if (!name) return
    const filters: BoardFilters = {
      status: board.status,
      priority: board.priority,
      type: board.type,
      assigneeId: board.assigneeId,
      observerId: board.observerId ?? null,
      pingPongOnly: board.pingPongOnly,
      slaState: board.slaState,
      search: board.search,
    }
    createSavedView.mutate(
      { name, filtersJson: JSON.stringify(filters) },
      {
        onSuccess: () => toast.success(`"${name}" 뷰를 저장했어요.`),
        onError: (err) => toast.error(err instanceof ApiError ? err.message : "뷰 저장에 실패했어요."),
      },
    )
  }

  return (
    <div className="mb-4 flex items-center gap-0.5 border-b border-border">
      {QUICK_VIEWS.map((v) => (
        <div
          key={v.id}
          className={tabClass(board.activeSavedViewId === null && board.activeQuickView === v.id)}
          onClick={() => dispatch(applyQuickView({ view: v.id, currentUserId: me?.id ?? null }))}
        >
          {v.label}
        </div>
      ))}

      {savedViewsQuery.data?.map((view) => (
        <div
          key={view.id}
          className={tabClass(board.activeSavedViewId === view.id)}
          onClick={() => {
            try {
              const filters = JSON.parse(view.filtersJson) as BoardFilters
              dispatch(applySavedView({ id: view.id, filters }))
            } catch {
              toast.error("저장된 뷰를 불러오지 못했어요 (필터 형식 오류).")
            }
          }}
        >
          {view.name}
        </div>
      ))}

      <button
        type="button"
        onClick={handleSaveView}
        title="현재 필터를 뷰로 저장"
        className="flex items-center gap-1 px-2.5 py-2 text-[12.5px] text-muted-foreground hover:text-foreground"
      >
        <PlusIcon className="size-3.5" />뷰 저장
      </button>
    </div>
  )
}
