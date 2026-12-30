import { toast } from "sonner"
import { useAppDispatch, useAppSelector } from "@/app/hooks"
import { useMeQuery } from "@/features/me/api"
import {
  useCreateSavedViewMutation,
  useDeleteSavedViewMutation,
  useSavedViewsQuery,
} from "@/features/saved-views/api"
import type { SavedViewDto } from "@/features/saved-views/types"
import { ApiError } from "@/shared/api/client"
import { useConfirm, usePrompt } from "@/shared/components/confirm/useConfirm"
import { applyQuickView, applySavedView, type BoardFilters, type QuickView } from "@/features/board/boardSlice"
import { cn } from "@/lib/utils"
import { PlusIcon, XIcon } from "lucide-react"
import { t } from "@/shared/i18n"

// "+ 뷰 저장"은 현재 필터 조합(BoardFilters)을 JSON으로 직렬화해서 POST /api/saved-views로 저장한다.
// 서버는 FiltersJson을 파싱/검증하지 않고 그대로 저장/반환하기만 하므로(SavedViewDtos.cs 주석 참고),
// 여기서 만든 JSON 형태를 그대로 다시 파싱해서 적용할 수 있는 것도 프론트 책임이다.
const QUICK_VIEWS: QuickView[] = ["all", "mine", "requested", "observing", "pingpong", "overdue", "closed"]

export function SavedViewTabs() {
  const dispatch = useAppDispatch()
  const board = useAppSelector((s) => s.board)
  const me = useMeQuery().data
  const savedViewsQuery = useSavedViewsQuery()
  const createSavedView = useCreateSavedViewMutation()
  const deleteSavedView = useDeleteSavedViewMutation()
  const confirm = useConfirm()

  const tabClass = (active: boolean) =>
    cn(
      "cursor-pointer border-b-2 border-transparent px-3 py-2 text-[13px] font-semibold text-muted-foreground transition-colors hover:text-foreground",
      active && "border-primary text-foreground",
    )

  const prompt = usePrompt()

  const handleSaveView = async () => {
    const name = await prompt({
      title: t("savedViews.saveTitle"),
      description: t("savedViews.saveDescription"),
      label: t("savedViews.nameLabel"),
      defaultValue: t("savedViews.defaultName"),
      confirmText: t("common.save"),
      maxLength: 100,
    })
    if (!name) return
    const filters: BoardFilters = {
      status: board.status,
      systemIds: board.systemIds,
      categoryIds: board.categoryIds,
      assigneeId: board.assigneeId,
      requesterId: board.requesterId ?? null,
      observerId: board.observerId ?? null,
      pingPongOnly: board.pingPongOnly,
      includeAllClosed: board.includeAllClosed ?? false,
      slaState: board.slaState,
      search: board.search,
    }
    createSavedView.mutate(
      { name, filtersJson: JSON.stringify(filters) },
      {
        onSuccess: () => toast.success(t("savedViews.saved", { name })),
        onError: (err) => toast.error(err instanceof ApiError ? err.message : t("savedViews.saveFailed")),
      },
    )
  }

  const handleDeleteView = async (view: SavedViewDto) => {
    const ok = await confirm({
      title: t("savedViews.deleteTitle", { name: view.name }),
      description: t("savedViews.deleteDescription"),
      confirmText: t("savedViews.deleteConfirm"),
      destructive: true,
    })
    if (!ok) return
    deleteSavedView.mutate(view.id, {
      onSuccess: () => {
        // 보고 있던 뷰를 지웠으면 "전체" 탭으로 돌아간다(탭은 사라졌는데 필터만 남아 있지 않게).
        if (board.activeSavedViewId === view.id) {
          dispatch(applyQuickView({ view: "all", currentUserId: me?.id ?? null }))
        }
        toast.success(t("savedViews.deleted", { name: view.name }))
      },
      onError: (err) => toast.error(err instanceof ApiError ? err.message : t("savedViews.deleteFailed")),
    })
  }

  return (
    <div className="mb-4 flex items-center gap-0.5 border-b border-border">
      {QUICK_VIEWS.map((v) => (
        <div
          key={v}
          className={tabClass(board.activeSavedViewId === null && board.activeQuickView === v)}
          onClick={() => dispatch(applyQuickView({ view: v, currentUserId: me?.id ?? null }))}
        >
          {t(`savedViews.quick.${v}`)}
        </div>
      ))}

      {savedViewsQuery.data?.map((view) => (
        <div
          key={view.id}
          className={cn(tabClass(board.activeSavedViewId === view.id), "group flex items-center gap-1")}
          onClick={() => {
            try {
              const filters = JSON.parse(view.filtersJson) as BoardFilters
              dispatch(applySavedView({ id: view.id, filters }))
            } catch {
              toast.error(t("savedViews.loadFailed"))
            }
          }}
        >
          {view.name}
          <button
            type="button"
            title={t("savedViews.deleteButton")}
            aria-label={t("savedViews.deleteButton")}
            className="rounded p-0.5 text-muted-foreground opacity-0 group-hover:opacity-100 focus-visible:opacity-100 hover:bg-secondary hover:text-foreground"
            onClick={(e) => {
              e.stopPropagation() // 탭 선택(onClick)까지 같이 실행되지 않게
              void handleDeleteView(view)
            }}
          >
            <XIcon className="size-3" />
          </button>
        </div>
      ))}

      <button
        type="button"
        onClick={handleSaveView}
        title={t("savedViews.saveTitle")}
        className="flex items-center gap-1 px-2.5 py-2 text-[12.5px] text-muted-foreground hover:text-foreground"
      >
        <PlusIcon className="size-3.5" />
        {t("savedViews.saveButton")}
      </button>
    </div>
  )
}
