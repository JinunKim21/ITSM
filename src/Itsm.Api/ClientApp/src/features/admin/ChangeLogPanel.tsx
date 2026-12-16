import { labelRecord, PRIORITY_META, TYPE_META } from "@/shared/lib/enumMeta"
import { formatDateTime } from "@/shared/lib/format"
import type { TicketPriority, TicketType } from "@/shared/api/types"
import { useAdminUsersQuery, useAppSettingsQuery, useChangeLogsQuery } from "./api"
import { tableWrapClass, tdClass, thClass } from "./adminTable"
import type { SettingChangeLogDto } from "./types"
import { t } from "@/shared/i18n"

// 설정 변경 이력(최신 200건). 서버는 원시 값(필드명, "Hardware/Urgent", "true")을 저장하고, 화면에서 사람이 읽는 말로 바꾼다.

const CATEGORY_LABEL = labelRecord<SettingChangeLogDto["category"]>(["SlaPolicy", "AppSetting", "UserAdmin"], (k) =>
  t(`admin.logs.categories.${k}`),
)

type SlaField = "FirstResponseHours" | "ResolutionHours" | "AutoCloseDaysAfterResolved"
const SLA_FIELD_LABEL: Readonly<Record<string, string>> = labelRecord<SlaField>(
  ["FirstResponseHours", "ResolutionHours", "AutoCloseDaysAfterResolved"],
  (k) => t(`admin.logs.slaFields.${k}`),
)

export function ChangeLogPanel() {
  const query = useChangeLogsQuery()
  const settings = useAppSettingsQuery().data
  const users = useAdminUsersQuery().data

  const describe = (log: SettingChangeLogDto): { target: string; field: string; from: string; to: string } => {
    const from = log.oldValue ?? "—"
    const to = log.newValue ?? "—"
    switch (log.category) {
      case "SlaPolicy": {
        const [type, priority] = log.target.split("/") as [TicketType, TicketPriority]
        const target = `${TYPE_META[type] ?? type} · ${PRIORITY_META[priority]?.label ?? priority}`
        return { target, field: SLA_FIELD_LABEL[log.field] ?? log.field, from, to }
      }
      case "AppSetting": {
        const s = settings?.find((x) => x.key === log.target)
        return {
          target: s?.label ?? log.target,
          field: s?.unit ? t("admin.logs.valueWithUnit", { unit: s.unit }) : t("admin.logs.value"),
          from,
          to,
        }
      }
      case "UserAdmin": {
        const u = users?.find((x) => x.email === log.target)
        const word = (v: string | null) =>
          v === "true" ? t("admin.logs.adminWord") : v === "false" ? t("admin.logs.regularWord") : "—"
        return {
          target: u ? `${u.name} (${u.email})` : log.target,
          field: t("admin.logs.access"),
          from: word(log.oldValue),
          to: word(log.newValue),
        }
      }
      default:
        return { target: log.target, field: log.field, from, to }
    }
  }

  return (
    <div className={tableWrapClass}>
      <table className="w-full border-collapse">
        <thead>
          <tr>
            <th className={thClass}>{t("admin.logs.when")}</th>
            <th className={thClass}>{t("admin.logs.category")}</th>
            <th className={thClass}>{t("admin.logs.target")}</th>
            <th className={thClass}>{t("admin.logs.field")}</th>
            <th className={thClass}>{t("admin.logs.change")}</th>
            <th className={thClass}>{t("admin.logs.changedBy")}</th>
          </tr>
        </thead>
        <tbody>
          {query.isLoading && (
            <tr>
              <td colSpan={6} className="px-4 py-10 text-center text-sm text-muted-foreground">
                {t("common.loading")}
              </td>
            </tr>
          )}
          {query.isError && (
            <tr>
              <td colSpan={6} className="px-4 py-10 text-center text-sm text-destructive">
                {t("admin.logs.loadError")}
              </td>
            </tr>
          )}
          {query.data?.length === 0 && (
            <tr>
              <td colSpan={6} className="px-4 py-10 text-center text-sm text-muted-foreground">
                {t("admin.logs.empty")}
              </td>
            </tr>
          )}
          {query.data?.map((log) => {
            const d = describe(log)
            return (
              <tr key={log.id}>
                <td className={`${tdClass} font-mono text-xs whitespace-nowrap text-muted-foreground`}>
                  {formatDateTime(log.changedAt)}
                </td>
                <td className={`${tdClass} text-xs`}>{CATEGORY_LABEL[log.category] ?? log.category}</td>
                <td className={tdClass}>{d.target}</td>
                <td className={`${tdClass} text-xs text-muted-foreground`}>{d.field}</td>
                <td className={`${tdClass} font-mono text-xs whitespace-nowrap`}>
                  <span className="text-muted-foreground">{d.from}</span>
                  <span className="mx-1.5 text-muted-foreground">→</span>
                  <span className="font-semibold text-foreground">{d.to}</span>
                </td>
                <td className={tdClass}>{log.changedByName}</td>
              </tr>
            )
          })}
        </tbody>
      </table>
    </div>
  )
}
