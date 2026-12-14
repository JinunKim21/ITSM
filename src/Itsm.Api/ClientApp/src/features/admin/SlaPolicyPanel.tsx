import { useState } from "react"
import { toast } from "sonner"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { ApiError } from "@/shared/api/client"
import { PRIORITY_META, TYPE_META } from "@/shared/lib/enumMeta"
import { PriorityDot } from "@/shared/components/PriorityDot"
import { useSlaPoliciesQuery, useUpdateSlaPolicyMutation } from "./api"
import { numberInputClass, tableWrapClass, tdClass, thClass } from "./adminTable"
import type { SlaPolicyDto } from "./types"

// 유형×우선순위별 SLA 정책. 바꾼 값은 이미 진행 중이거나 해결된 티켓에도 바로 적용된다
// (SLA 초과 표시와 자동 종료가 매번 현재 정책으로 다시 계산하므로).

export function SlaPolicyPanel() {
  const query = useSlaPoliciesQuery()

  return (
    <div className="space-y-3">
      <p className="text-xs text-muted-foreground">
        <b className="text-foreground">해결 목표</b>를 넘기면(사용자 답변 대기 등으로 정지된 시간은 제외) 목록에{" "}
        <b className="text-foreground">SLA 초과</b>로 표시되고, 해결됨 상태로{" "}
        <b className="text-foreground">자동 종료</b> 일수가 지나면 자동으로 종료됩니다. 바꾼 값은 진행 중·해결된 티켓에도 바로
        적용됩니다.
      </p>

      {query.isError && <p className="text-sm text-destructive">SLA 정책을 불러오지 못했어요.</p>}

      <div className={tableWrapClass}>
        <table className="w-full border-collapse">
          <thead>
            <tr>
              <th className={thClass}>유형</th>
              <th className={thClass}>우선순위</th>
              <th className={thClass}>최초 응답 목표 (시간)</th>
              <th className={thClass}>해결 목표 (시간)</th>
              <th className={thClass}>자동 종료 (해결 후 일)</th>
              <th className={thClass} />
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
        최초 응답 목표는 아직 화면 표시에 쓰이지 않습니다(값만 관리).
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
      toast.error("정수로 입력해 주세요.")
      return
    }
    mutation.mutate(
      { id: policy.id, body },
      {
        onSuccess: () =>
          toast.success(`${TYPE_META[policy.type]} · ${PRIORITY_META[policy.priority].label} SLA 정책을 저장했어요.`),
        onError: (err) => toast.error(err instanceof ApiError ? err.message : "저장하지 못했어요."),
      },
    )
  }

  return (
    <tr className={dirty ? "bg-primary/5" : undefined}>
      <td className={tdClass}>{TYPE_META[policy.type]}</td>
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
            되돌리기
          </Button>
        )}
        <Button size="sm" onClick={save} disabled={!dirty || mutation.isPending}>
          저장
        </Button>
      </td>
    </tr>
  )
}
