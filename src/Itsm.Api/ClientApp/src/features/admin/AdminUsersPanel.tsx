import { toast } from "sonner"
import { Button } from "@/components/ui/button"
import { Badge } from "@/components/ui/badge"
import { ApiError } from "@/shared/api/client"
import { useMeQuery } from "@/features/me/api"
import { useConfirm } from "@/shared/components/confirm/useConfirm"
import { useAdminUsersQuery, useSetUserAdminMutation } from "./api"
import { tableWrapClass, tdClass, thClass } from "./adminTable"
import type { AdminUserDto } from "./types"
import { t } from "@/shared/i18n"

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
        title: t("admin.users.selfRevokeTitle"),
        description: t("admin.users.selfRevokeDescription"),
        confirmText: t("admin.users.selfRevokeConfirm"),
        destructive: true,
      }))
    ) {
      return
    }
    mutation.mutate(
      { userId: user.id, isAdmin: next },
      {
        onSuccess: () =>
          toast.success(next ? t("admin.users.granted", { name: user.name }) : t("admin.users.revoked", { name: user.name })),
        onError: (err) => toast.error(err instanceof ApiError ? err.message : t("admin.users.changeFailed")),
      },
    )
  }

  return (
    <div className="space-y-3">
      <p className="text-xs text-muted-foreground">
        {t("admin.users.help")}
      </p>
      {query.isError && <p className="text-sm text-destructive">{t("admin.users.loadError")}</p>}
      <div className={tableWrapClass}>
        <table className="w-full border-collapse">
          <thead>
            <tr>
              <th className={thClass}>{t("admin.users.name")}</th>
              <th className={thClass}>{t("admin.users.email")}</th>
              <th className={thClass}>{t("admin.users.department")}</th>
              <th className={thClass}>{t("admin.users.role")}</th>
              <th className={thClass} />
            </tr>
          </thead>
          <tbody>
            {query.isLoading && (
              <tr>
                <td colSpan={5} className="px-4 py-10 text-center text-sm text-muted-foreground">
                  {t("common.loading")}
                </td>
              </tr>
            )}
            {query.data?.map((u) => (
              <tr key={u.id}>
                <td className={`${tdClass} font-medium`}>
                  {u.name}
                  {u.id === me?.id && <span className="ml-1.5 text-xs text-muted-foreground">{t("admin.users.me")}</span>}
                </td>
                <td className={`${tdClass} font-mono text-xs text-muted-foreground`}>{u.email}</td>
                <td className={tdClass}>{u.department}</td>
                <td className={tdClass}>{u.isAdmin ? <Badge>{t("admin.users.admin")}</Badge> : <span className="text-xs text-muted-foreground">—</span>}</td>
                <td className={`${tdClass} text-right`}>
                  <Button
                    variant={u.isAdmin ? "outline" : "secondary"}
                    size="sm"
                    disabled={mutation.isPending}
                    onClick={() => toggle(u)}
                  >
                    {u.isAdmin ? t("admin.users.revoke") : t("admin.users.grant")}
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
