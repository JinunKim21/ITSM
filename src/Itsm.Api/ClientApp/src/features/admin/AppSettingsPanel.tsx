import { useState } from "react"
import { toast } from "sonner"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { ApiError } from "@/shared/api/client"
import { formatDateTime } from "@/shared/lib/format"
import { useAppSettingsQuery, useUpdateAppSettingMutation } from "./api"
import { numberInputClass } from "./adminTable"
import type { AppSettingDto } from "./types"
import { t } from "@/shared/i18n"

// 전역 설정. 어떤 설정이 있는지는 서버(Features/Admin/AppSettingDefinitions.cs)가 정하고, 화면은 받은 목록을 그대로 그린다.
// 새 설정은 서버에 정의만 추가하면 여기에 자동으로 나타난다.

export function AppSettingsPanel() {
  const query = useAppSettingsQuery()

  if (query.isError) return <p className="text-sm text-destructive">{t("admin.settings.loadError")}</p>
  if (query.isLoading) return <p className="text-sm text-muted-foreground">{t("common.loading")}</p>

  return (
    <div className="space-y-3">
      {query.data?.map((s) => (
        <AppSettingRow key={`${s.key}-${s.value}`} setting={s} />
      ))}
    </div>
  )
}

function AppSettingRow({ setting }: { setting: AppSettingDto }) {
  const mutation = useUpdateAppSettingMutation()
  const [value, setValue] = useState(String(setting.value))
  const dirty = value !== String(setting.value)

  const save = () => {
    const n = Number(value)
    if (!Number.isInteger(n)) {
      toast.error(t("admin.integerRequired"))
      return
    }
    mutation.mutate(
      { key: setting.key, value: n },
      {
        onSuccess: () => toast.success(t("admin.settings.saved", { label: setting.label })),
        onError: (err) => toast.error(err instanceof ApiError ? err.message : t("admin.saveFailed")),
      },
    )
  }

  return (
    <div className="flex flex-wrap items-center justify-between gap-4 rounded-[10px] border border-border bg-card px-4 py-3.5">
      <div className="min-w-0 flex-1">
        <div className="text-sm font-semibold text-foreground">{setting.label}</div>
        <p className="mt-0.5 text-xs text-muted-foreground">{setting.description}</p>
        <p className="mt-1 font-mono text-[10.5px] text-muted-foreground">
          {t("admin.settings.meta", {
            key: setting.key,
            def: setting.defaultValue,
            min: setting.min,
            max: setting.max,
            unit: setting.unit,
          })}
          {setting.updatedAt &&
            t("admin.settings.changedBy", {
              time: formatDateTime(setting.updatedAt),
              name: setting.updatedByName ?? "",
            })}
        </p>
      </div>
      <div className="flex items-center gap-2">
        <Input
          type="number"
          min={setting.min}
          max={setting.max}
          className={numberInputClass}
          value={value}
          onChange={(e) => setValue(e.target.value)}
        />
        <span className="text-xs text-muted-foreground">{setting.unit}</span>
        <Button size="sm" onClick={save} disabled={!dirty || mutation.isPending}>
          {t("common.save")}
        </Button>
      </div>
    </div>
  )
}
