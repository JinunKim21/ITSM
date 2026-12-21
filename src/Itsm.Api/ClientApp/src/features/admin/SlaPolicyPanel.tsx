import { useState } from "react"
import { toast } from "sonner"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { ApiError } from "@/shared/api/client"
import { PRIORITY_META } from "@/shared/lib/enumMeta"
import { PriorityDot } from "@/shared/components/PriorityDot"
import { useSlaPoliciesQuery, useUpdateSlaPolicyMutation } from "./api"
import { numberInputClass, tableWrapClass, tdClass, thClass } from "./adminTable"
import type { SlaPolicyDto } from "./types"
import { t } from "@/shared/i18n"
import { Trans } from "react-i18next"

// 카테고리×우선순위별 SLA 정책(카테고리를 추가하면 두 행이 기본값으로 생긴다 — 시스템·카테고리 탭). 바꾼 값은 이미 진행 중이거나 해결된 티켓에도 바로 적용된다
// (SLA 초과 표시와 자동 종료가 매번 현재 정책으로 다시 계산하므로).

export function SlaPolicyPanel() {
  const query = useSlaPoliciesQuery()

  return (
    <div className="space-y-3">
      <p className="text-xs text-muted-foreground">
        <Trans i18nKey="admin.sla.help" components={{ b: <b className="text-foreground" /> }} />
      </p>

      {query.isError && <p className="text-sm text-destructive">{t("admin.sla.loadError")}</p>}

      <div className={tableWrapClass}>
        <table className="w-full border-collapse">
          <thead>
            <tr>
              <th className={thClass}>{t("admin.sla.category")}</th>
              <th className={thClass}>{t("admin.sla.priority")}</th>
              <th className={thClass}>{t("admin.sla.firstResponse")}</th>
              <th className={thClass}>{t("admin.sla.resolution")}</th>
              <th className={thClass}>{t("admin.sla.autoClose")}</th>
              <th className={thClass} />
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
            {query.data?.map((p) => (
              // 저장 후 서버 값이 바뀌면 key가 바뀌어 입력 상태가 서버 값으로 초기화된다.
              <SlaPolicyRow
                key={`${p.id}-${p.firstResponseHours}-${p.resolutionHours}-${p.autoCloseDaysAfterResolved}`}
                policy={p}
              />
            ))}
          </tbody>
        </table>
      </div>
      <p className="text-[11px] text-muted-foreground">
        {t("admin.sla.firstResponseNote")}
      </p>
    </div>
  )
}

function SlaPolicyRow({ policy }: { policy: SlaPolicyDto }) {
  const mutation = useUpdateSlaPolicyMutation()
  const [firstResponse, setFirstResponse] = useState(String(policy.firstResponseHours))
  const [resolution, setResolution] = useState(String(policy.resolutionHours))
  const [autoClose, setAutoClose] = useState(String(policy.autoCloseDaysAfterResolved))

  const dirty =
    firstResponse !== String(policy.firstResponseHours) ||
    resolution !== String(policy.resolutionHours) ||
    autoClose !== String(policy.autoCloseDaysAfterResolved)

  const reset = () => {
    setFirstResponse(String(policy.firstResponseHours))
    setResolution(String(policy.resolutionHours))
    setAutoClose(String(policy.autoCloseDaysAfterResolved))
  }

  const save = () => {
    const body = {
      firstResponseHours: Number(firstResponse),
      resolutionHours: Number(resolution),
      autoCloseDaysAfterResolved: Number(autoClose),
    }
    if (Object.values(body).some((v) => !Number.isInteger(v))) {
      toast.error(t("admin.integerRequired"))
      return
    }
    mutation.mutate(
      { id: policy.id, body },
      {
        onSuccess: () =>
          toast.success(
            t("admin.sla.saved", { target: `${policy.categoryName} · ${PRIORITY_META[policy.priority].label}` }),
          ),
        onError: (err) => toast.error(err instanceof ApiError ? err.message : t("admin.saveFailed")),
      },
    )
  }

  return (
    <tr className={dirty ? "bg-primary/5" : undefined}>
      <td className={tdClass}>
        <span className={policy.categoryIsActive ? undefined : "text-muted-foreground"}>{policy.categoryName}</span>
        {!policy.categoryIsActive && (
          <span className="ml-1.5 text-[11px] text-muted-foreground" title={t("admin.sla.categoryInactive")}>
            ({t("common.notInUse")})
          </span>
        )}
      </td>
      <td className={tdClass}>
        <PriorityDot priority={policy.priority} />
      </td>
      <td className={tdClass}>
        <Input type="number" min={1} className={numberInputClass} value={firstResponse} onChange={(e) => setFirstResponse(e.target.value)} />
      </td>
      <td className={tdClass}>
        <Input type="number" min={1} className={numberInputClass} value={resolution} onChange={(e) => setResolution(e.target.value)} />
      </td>
      <td className={tdClass}>
        <Input type="number" min={1} className={numberInputClass} value={autoClose} onChange={(e) => setAutoClose(e.target.value)} />
      </td>
      <td className={`${tdClass} text-right whitespace-nowrap`}>
        {dirty && (
          <Button variant="ghost" size="sm" onClick={reset} disabled={mutation.isPending}>
            {t("admin.revert")}
          </Button>
        )}
        <Button size="sm" onClick={save} disabled={!dirty || mutation.isPending}>
          {t("common.save")}
        </Button>
      </td>
    </tr>
  )
}
