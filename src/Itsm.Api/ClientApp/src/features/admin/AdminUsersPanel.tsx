import { toast } from "sonner"
import { Button } from "@/components/ui/button"
import { Badge } from "@/components/ui/badge"
import { ApiError } from "@/shared/api/client"
import { useMeQuery } from "@/features/me/api"
import { useConfirm } from "@/shared/components/confirm/useConfirm"
import { useAdminUsersQuery, useSetUserAdminMutation } from "./api"
import { tableWrapClass, tdClass, thClass } from "./adminTable"
import type { AdminUserDto } from "./types"

// 관리자 지정/해제. 마지막 관리자는 서버가 해제를 막는다(409).

export function AdminUsersPanel() {
  const query = useAdminUsersQuery()
  const me = useMeQuery().data
  const mutation = useSetUserAdminMutation()

  const confirm = useConfirm()

  const toggle = async (user: AdminUserDto) => {
    const next = !user.isAdmin
    if (
      !next &&
      user.id === me?.id &&
      !(await confirm({
        title: "본인의 관리자 권한을 해제할까요?",
        description: "해제하면 이 관리자 페이지에 다시 들어올 수 없어요.",
        confirmText: "해제",
        destructive: true,
      }))
    ) {
      return
    }
    mutation.mutate(
      { userId: user.id, isAdmin: next },
      {
        onSuccess: () => toast.success(next ? `${user.name}님을 관리자로 지정했어요.` : `${user.name}님의 관리자 권한을 해제했어요.`),
        onError: (err) => toast.error(err instanceof ApiError ? err.message : "변경하지 못했어요."),
      },
    )
  }

  return (
    <div className="space-y-3">
      <p className="text-xs text-muted-foreground">
        관리자는 이 페이지에서 SLA 정책과 설정을 바꿀 수 있습니다. 티켓의 요청자·담당자·참조자와는 별개의 권한입니다.
      </p>
      {query.isError && <p className="text-sm text-destructive">사용자 목록을 불러오지 못했어요.</p>}
      <div className={tableWrapClass}>
        <table className="w-full border-collapse">
          <thead>
            <tr>
              <th className={thClass}>이름</th>
              <th className={thClass}>이메일</th>
              <th className={thClass}>부서</th>
              <th className={thClass}>권한</th>
              <th className={thClass} />
            </tr>
          </thead>
          <tbody>
            {query.isLoading && (
              <tr>
                <td colSpan={5} className="px-4 py-10 text-center text-sm text-muted-foreground">
                  불러오는 중...
                </td>
              </tr>
            )}
            {query.data?.map((u) => (
              <tr key={u.id}>
                <td className={`${tdClass} font-medium`}>
                  {u.name}
                  {u.id === me?.id && <span className="ml-1.5 text-xs text-muted-foreground">(나)</span>}
                </td>
                <td className={`${tdClass} font-mono text-xs text-muted-foreground`}>{u.email}</td>
                <td className={tdClass}>{u.department}</td>
                <td className={tdClass}>{u.isAdmin ? <Badge>관리자</Badge> : <span className="text-xs text-muted-foreground">—</span>}</td>
                <td className={`${tdClass} text-right`}>
                  <Button
                    variant={u.isAdmin ? "outline" : "secondary"}
                    size="sm"
                    disabled={mutation.isPending}
                    onClick={() => toggle(u)}
                  >
                    {u.isAdmin ? "관리자 해제" : "관리자 지정"}
                  </Button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  )
}
