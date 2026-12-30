import { useState } from "react"
import { toast } from "sonner"
import { Trans } from "react-i18next"
import { ChevronLeftIcon, ChevronRightIcon } from "lucide-react"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { ApiError } from "@/shared/api/client"
import { useConfirm } from "@/shared/components/confirm/useConfirm"
import { formatCalendarDate } from "@/shared/lib/format"
import { t } from "@/shared/i18n"
import { useAddHolidayMutation, useDeleteHolidayMutation, useHolidaysQuery } from "./api"
import { tableWrapClass, tdClass, thClass } from "./adminTable"
import type { HolidayDto } from "./types"

// SLA·자동 종료가 세지 않는 휴일. 한국 공휴일·대체공휴일은 서버가 계산해 주고(id 없음, 삭제 불가), 여기서는 추가 휴일만 등록·삭제한다.

/** 서버 KoreanHolidays.MinYear/MaxYear와 같은 값. */
const MIN_YEAR = 2026
const MAX_YEAR = 2050

export function HolidayPanel() {
  const [year, setYear] = useState(() => Math.min(MAX_YEAR, Math.max(MIN_YEAR, new Date().getFullYear())))
  const [date, setDate] = useState("")
  const [name, setName] = useState("")
  const query = useHolidaysQuery(year)
  const addHoliday = useAddHolidayMutation()
  const deleteHoliday = useDeleteHolidayMutation()
  const confirm = useConfirm()

  const canAdd = date !== "" && name.trim() !== "" && !addHoliday.isPending

  const add = () => {
    addHoliday.mutate(
      { date, name: name.trim() },
      {
        onSuccess: (added) => {
          toast.success(t("admin.holidays.added", { name: added.name }))
          setYear(Number(added.date.slice(0, 4))) // 다른 해의 날짜를 넣었으면 그 해 목록에서 바로 보이게
          setDate("")
          setName("")
        },
        onError: (err) => toast.error(err instanceof ApiError ? err.message : t("admin.saveFailed")),
      },
    )
  }

  const remove = async (holiday: HolidayDto, id: number) => {
    const ok = await confirm({
      title: t("admin.holidays.deleteTitle", { name: holiday.name }),
      description: t("admin.holidays.deleteDescription", { date: formatCalendarDate(holiday.date) }),
      confirmText: t("common.delete"),
      destructive: true,
    })
    if (!ok) return
    deleteHoliday.mutate(id, {
      onSuccess: () => toast.success(t("admin.holidays.deleted", { name: holiday.name })),
      onError: (err) => toast.error(err instanceof ApiError ? err.message : t("admin.holidays.deleteFailed")),
    })
  }

  return (
    <div className="space-y-3">
      <p className="text-xs text-muted-foreground">
        <Trans i18nKey="admin.holidays.help" components={{ b: <b className="text-foreground" /> }} />
      </p>

      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex items-center gap-1">
          <Button
            variant="ghost"
            size="sm"
            aria-label={t("admin.holidays.prevYear")}
            disabled={year <= MIN_YEAR}
            onClick={() => setYear(year - 1)}
          >
            <ChevronLeftIcon className="size-4" />
          </Button>
          <span className="w-14 text-center font-mono text-sm font-semibold">{year}</span>
          <Button
            variant="ghost"
            size="sm"
            aria-label={t("admin.holidays.nextYear")}
            disabled={year >= MAX_YEAR}
            onClick={() => setYear(year + 1)}
          >
            <ChevronRightIcon className="size-4" />
          </Button>
        </div>

        <form
          className="flex flex-wrap items-center gap-2"
          onSubmit={(e) => {
            e.preventDefault()
            if (canAdd) add()
          }}
        >
          <Input
            type="date"
            aria-label={t("admin.holidays.date")}
            className="h-8 w-40"
            min={`${MIN_YEAR}-01-01`}
            max={`${MAX_YEAR}-12-31`}
            value={date}
            onChange={(e) => setDate(e.target.value)}
          />
          <Input
            aria-label={t("admin.holidays.name")}
            className="h-8 w-56"
            placeholder={t("admin.holidays.namePlaceholder")}
            value={name}
            onChange={(e) => setName(e.target.value)}
          />
          <Button type="submit" size="sm" disabled={!canAdd}>
            {t("admin.holidays.add")}
          </Button>
        </form>
      </div>

      {query.isError && <p className="text-sm text-destructive">{t("admin.holidays.loadError")}</p>}

      <div className={tableWrapClass}>
        <table className="w-full border-collapse">
          <thead>
            <tr>
              <th className={thClass}>{t("admin.holidays.date")}</th>
              <th className={thClass}>{t("admin.holidays.name")}</th>
              <th className={thClass}>{t("admin.holidays.kind")}</th>
              <th className={thClass} />
            </tr>
          </thead>
          <tbody>
            {query.isLoading && (
              <tr>
                <td colSpan={4} className="px-4 py-10 text-center text-sm text-muted-foreground">
                  {t("common.loading")}
                </td>
              </tr>
            )}
            {query.data?.map((h) => {
              const id = h.id
              return (
                <tr key={h.date}>
                  <td className={`${tdClass} whitespace-nowrap`}>{formatCalendarDate(h.date)}</td>
                  <td className={`${tdClass} font-medium`}>{h.name}</td>
                  <td className={`${tdClass} text-xs text-muted-foreground`}>
                    {id === null ? t("admin.holidays.builtIn") : t("admin.holidays.extra")}
                  </td>
                  <td className={`${tdClass} text-right`}>
                    {id !== null && (
                      <Button variant="outline" size="sm" disabled={deleteHoliday.isPending} onClick={() => void remove(h, id)}>
                        {t("common.delete")}
                      </Button>
                    )}
                  </td>
                </tr>
              )
            })}
          </tbody>
        </table>
      </div>
    </div>
  )
}
