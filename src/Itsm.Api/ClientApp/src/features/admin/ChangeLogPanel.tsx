import { PRIORITY_META, TYPE_META } from "@/shared/lib/enumMeta"
import { formatDateTime } from "@/shared/lib/format"
import type { TicketPriority, TicketType } from "@/shared/api/types"
import { useAdminUsersQuery, useAppSettingsQuery, useChangeLogsQuery } from "./api"
import { tableWrapClass, tdClass, thClass } from "./adminTable"
import type { SettingChangeLogDto } from "./types"

// 설정 변경 이력(최신 200건). 서버는 원시 값(필드명, "Hardware/Urgent", "true")을 저장하고, 화면에서 사람이 읽는 말로 바꾼다.

const CATEGORY_LABEL: Record<SettingChangeLogDto["category"], string> = {
  SlaPolicy: "SLA 정책",
  AppSetting: "설정",
  UserAdmin: "관리자",
}

const SLA_FIELD_LABEL: Record<string, string> = {
  FirstResponseHours: "최초 응답 목표 (시간)",
  ResolutionHours: "해결 목표 (시간)",
  AutoCloseDaysAfterResolved: "자동 종료 (일)",
}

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
        return { target: s?.label ?? log.target, field: s?.unit ? `값 (${s.unit})` : "값", from, to }
      }
      case "UserAdmin": {
        const u = users?.find((x) => x.email === log.target)
        const word = (v: string | null) => (v === "true" ? "관리자" : v === "false" ? "일반" : "—")
        return { target: u ? `${u.name} (${u.email})` : log.target, field: "권한", from: word(log.oldValue), to: word(log.newValue) }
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
            <th className={thClass}>일시</th>
            <th className={thClass}>구분</th>
            <th className={thClass}>대상</th>
            <th className={thClass}>항목</th>
            <th className={thClass}>변경</th>
            <th className={thClass}>변경자</th>
          </tr>
        </thead>
        <tbody>
          {query.isLoading && (
            <tr>
              <td colSpan={6} className="px-4 py-10 text-center text-sm text-muted-foreground">
                불러오는 중...
              </td>
            </tr>
          )}
          {query.isError && (
            <tr>
              <td colSpan={6} className="px-4 py-10 text-center text-sm text-destructive">
                변경 이력을 불러오지 못했어요.
              </td>
            </tr>
          )}
          {query.data?.length === 0 && (
            <tr>
              <td colSpan={6} className="px-4 py-10 text-center text-sm text-muted-foreground">
                아직 변경 이력이 없어요.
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
