import { useState, type FormEvent } from "react"
import { toast } from "sonner"
import { Trans } from "react-i18next"
import { ArrowDownIcon, ArrowUpIcon } from "lucide-react"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { cn } from "@/lib/utils"
import { ApiError } from "@/shared/api/client"
import { t } from "@/shared/i18n"
import {
  useClassificationsQuery,
  useCreateClassificationMutation,
  useReorderClassificationsMutation,
  useUpdateClassificationMutation,
} from "@/features/classification/api"
import type { ClassificationItemDto, ClassificationKind } from "@/features/classification/types"
import { tableWrapClass, tdClass, thClass } from "./adminTable"

// 티켓 분류(시스템·카테고리) 목록 관리 — 추가, 이름 변경, 사용/사용 안 함, 순서.
// 지우기는 없다(티켓이 참조함). 순서는 새 티켓의 선택 목록과 게시판 그룹 순서에 그대로 쓰인다.
// 서버: Features/Classification (변경은 변경 이력 탭에 남는다).

export function ClassificationPanel() {
  const query = useClassificationsQuery()

  return (
    <div className="space-y-3">
      <p className="text-xs text-muted-foreground">
        <Trans i18nKey="admin.classification.help" components={{ b: <b className="text-foreground" /> }} />
      </p>
      {query.isError && <p className="text-sm text-destructive">{t("admin.classification.loadError")}</p>}
      {query.isLoading && <p className="text-sm text-muted-foreground">{t("common.loading")}</p>}
      {query.data && (
        <div className="grid gap-5 lg:grid-cols-2">
          <ClassificationList kind="systems" title={t("admin.classification.systems")} items={query.data.systems} />
          <ClassificationList kind="categories" title={t("admin.classification.categories")} items={query.data.categories} />
        </div>
      )}
    </div>
  )
}

function ClassificationList({ kind, title, items }: { kind: ClassificationKind; title: string; items: ClassificationItemDto[] }) {
  const create = useCreateClassificationMutation(kind)
  const reorder = useReorderClassificationsMutation(kind)
  const [newName, setNewName] = useState("")

  const add = (e: FormEvent) => {
    e.preventDefault()
    const name = newName.trim()
    if (!name) return
    create.mutate(name, {
      onSuccess: (item) => {
        setNewName("")
        toast.success(t("admin.classification.added", { name: item.name }))
      },
      onError: (err) => toast.error(err instanceof ApiError ? err.message : t("admin.saveFailed")),
    })
  }

  const move = (index: number, delta: -1 | 1) => {
    const ids = items.map((i) => i.id)
    const target = index + delta
    if (target < 0 || target >= ids.length) return
    ;[ids[index], ids[target]] = [ids[target], ids[index]]
    reorder.mutate(ids, {
      onError: (err) => toast.error(err instanceof ApiError ? err.message : t("admin.classification.reorderFailed")),
    })
  }

  return (
    <section>
      <h2 className="mb-2 text-[13px] font-bold text-foreground">{title}</h2>
      <div className={tableWrapClass}>
        <table className="w-full border-collapse">
          <thead>
            <tr>
              <th className={cn(thClass, "w-16")} />
              <th className={thClass}>{t("admin.classification.name")}</th>
              <th className={thClass}>{t("admin.classification.state")}</th>
            </tr>
          </thead>
          <tbody>
            {items.map((item, i) => (
              <tr key={item.id} className={item.isActive ? undefined : "bg-secondary/60"}>
                <td className={cn(tdClass, "whitespace-nowrap")}>
                  <Button
                    variant="ghost"
                    size="icon-sm"
                    aria-label={t("admin.classification.moveUp")}
                    title={t("admin.classification.moveUp")}
                    disabled={i === 0 || reorder.isPending}
                    onClick={() => move(i, -1)}
                  >
                    <ArrowUpIcon className="size-3.5" />
                  </Button>
                  <Button
                    variant="ghost"
                    size="icon-sm"
                    aria-label={t("admin.classification.moveDown")}
                    title={t("admin.classification.moveDown")}
                    disabled={i === items.length - 1 || reorder.isPending}
                    onClick={() => move(i, 1)}
                  >
                    <ArrowDownIcon className="size-3.5" />
                  </Button>
                </td>
                {/* 저장 후 이름·상태가 바뀌면 key가 바뀌어 입력칸이 서버 값으로 초기화된다. */}
                <ClassificationRowCells key={`${item.name}-${item.isActive}`} kind={kind} item={item} />
              </tr>
            ))}
          </tbody>
        </table>
        <form onSubmit={add} className="flex items-center gap-2 border-t border-border bg-secondary/40 px-3 py-2.5">
          <Input
            value={newName}
            onChange={(e) => setNewName(e.target.value)}
            placeholder={t("admin.classification.newPlaceholder")}
            maxLength={100}
            className="h-8 flex-1"
          />
          <Button type="submit" size="sm" disabled={!newName.trim() || create.isPending}>
            {t("admin.classification.add")}
          </Button>
        </form>
      </div>
    </section>
  )
}

function ClassificationRowCells({ kind, item }: { kind: ClassificationKind; item: ClassificationItemDto }) {
  const update = useUpdateClassificationMutation(kind)
  const [name, setName] = useState(item.name)
  const renamed = name.trim() !== item.name

  const save = (next: { name: string; isActive: boolean }) =>
    update.mutate(
      { id: item.id, ...next },
      {
        onSuccess: (saved) => toast.success(t("admin.classification.saved", { name: saved.name })),
        onError: (err) => toast.error(err instanceof ApiError ? err.message : t("admin.saveFailed")),
      },
    )

  return (
    <>
      <td className={tdClass}>
        <form
          className="flex items-center gap-2"
          onSubmit={(e) => {
            e.preventDefault()
            if (renamed && name.trim()) save({ name: name.trim(), isActive: item.isActive })
          }}
        >
          <Input
            aria-label={t("admin.classification.name")}
            value={name}
            onChange={(e) => setName(e.target.value)}
            maxLength={100}
            className={cn("h-8", !item.isActive && "text-muted-foreground")}
          />
          {renamed && (
            <>
              <Button type="button" variant="ghost" size="sm" onClick={() => setName(item.name)} disabled={update.isPending}>
                {t("admin.revert")}
              </Button>
              <Button type="submit" size="sm" disabled={!name.trim() || update.isPending}>
                {t("common.save")}
              </Button>
            </>
          )}
        </form>
      </td>
      <td className={cn(tdClass, "whitespace-nowrap")}>
        <span className={cn("mr-2 text-xs", item.isActive ? "text-foreground" : "text-muted-foreground")}>
          {item.isActive ? t("admin.classification.active") : t("admin.classification.inactive")}
        </span>
        <Button
          variant="outline"
          size="sm"
          disabled={update.isPending}
          onClick={() => save({ name: item.name, isActive: !item.isActive })}
        >
          {item.isActive ? t("admin.classification.disable") : t("admin.classification.enable")}
        </Button>
      </td>
    </>
  )
}
