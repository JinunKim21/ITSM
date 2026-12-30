import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query"
import { apiFetch } from "@/shared/api/client"
import { ticketKeys } from "@/shared/api/queryKeys"
import { meKeys } from "@/features/me/api"
import { getLanguage } from "@/shared/i18n"
import type {
  AdminUserDto,
  AppSettingDto,
  HolidayDto,
  SettingChangeLogDto,
  SlaPolicyDto,
  UpdateSlaPolicyRequest,
} from "./types"

// 관리자 페이지 API — 백엔드 Features/Admin/AdminController.cs와 짝. 전부 관리자만 호출 가능(아니면 403).

export const adminKeys = {
  all: ["admin"] as const,
  slaPolicies: () => [...adminKeys.all, "sla-policies"] as const,
  holidays: () => [...adminKeys.all, "holidays"] as const,
  settings: () => [...adminKeys.all, "settings"] as const,
  users: () => [...adminKeys.all, "users"] as const,
  changeLogs: () => [...adminKeys.all, "change-logs"] as const,
}

export const getSlaPolicies = () => apiFetch<SlaPolicyDto[]>(`/api/admin/sla-policies`)
export const updateSlaPolicy = (id: number, body: UpdateSlaPolicyRequest) =>
  apiFetch<SlaPolicyDto>(`/api/admin/sla-policies/${id}`, { method: "PUT", body })

export const getHolidays = (year: number) => apiFetch<HolidayDto[]>(`/api/admin/holidays?year=${year}`)
export const addHoliday = (body: { date: string; name: string }) =>
  apiFetch<HolidayDto>(`/api/admin/holidays`, { method: "POST", body })
export const deleteHoliday = (id: number) => apiFetch<HolidayDto>(`/api/admin/holidays/${id}`, { method: "DELETE" })

export const getAppSettings = () => apiFetch<AppSettingDto[]>(`/api/admin/settings`)
export const updateAppSetting = (key: string, value: number) =>
  apiFetch<AppSettingDto>(`/api/admin/settings/${encodeURIComponent(key)}`, { method: "PUT", body: { value } })

export const getAdminUsers = () => apiFetch<AdminUserDto[]>(`/api/admin/users`)
export const setUserAdmin = (userId: number, isAdmin: boolean) =>
  apiFetch<AdminUserDto>(`/api/admin/users/${userId}/admin`, { method: "PUT", body: { isAdmin } })

export const getChangeLogs = () => apiFetch<SettingChangeLogDto[]>(`/api/admin/change-logs?take=200`)

export function useSlaPoliciesQuery() {
  return useQuery({ queryKey: adminKeys.slaPolicies(), queryFn: getSlaPolicies })
}

export function useUpdateSlaPolicyMutation() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, body }: { id: number; body: UpdateSlaPolicyRequest }) => updateSlaPolicy(id, body),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: adminKeys.slaPolicies() })
      void queryClient.invalidateQueries({ queryKey: adminKeys.changeLogs() })
      // 해결 목표 시간이 바뀌면 목록·상세의 "SLA 초과" 표시가 달라진다.
      void queryClient.invalidateQueries({ queryKey: ticketKeys.all })
    },
  })
}

// 휴일·일반 설정의 이름은 서버가 요청 언어로 준다 → 캐시 키에 언어를 넣어 언어를 바꾸면 바로 다시 받는다.
export function useHolidaysQuery(year: number) {
  return useQuery({ queryKey: [...adminKeys.holidays(), getLanguage(), year], queryFn: () => getHolidays(year) })
}

/** 휴일이 바뀌면 목록·상세의 "SLA 초과"와 정지 누적도 달라진다. */
function useInvalidateAfterHolidayChange() {
  const queryClient = useQueryClient()
  return () => {
    void queryClient.invalidateQueries({ queryKey: adminKeys.holidays() })
    void queryClient.invalidateQueries({ queryKey: adminKeys.changeLogs() })
    void queryClient.invalidateQueries({ queryKey: ticketKeys.all })
  }
}

export function useAddHolidayMutation() {
  const onSuccess = useInvalidateAfterHolidayChange()
  return useMutation({ mutationFn: addHoliday, onSuccess })
}

export function useDeleteHolidayMutation() {
  const onSuccess = useInvalidateAfterHolidayChange()
  return useMutation({ mutationFn: deleteHoliday, onSuccess })
}

export function useAppSettingsQuery() {
  return useQuery({ queryKey: [...adminKeys.settings(), getLanguage()], queryFn: getAppSettings })
}

export function useUpdateAppSettingMutation() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ key, value }: { key: string; value: number }) => updateAppSetting(key, value),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: adminKeys.settings() })
      void queryClient.invalidateQueries({ queryKey: adminKeys.changeLogs() })
    },
  })
}

export function useAdminUsersQuery() {
  return useQuery({ queryKey: adminKeys.users(), queryFn: getAdminUsers })
}

export function useSetUserAdminMutation() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ userId, isAdmin }: { userId: number; isAdmin: boolean }) => setUserAdmin(userId, isAdmin),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: adminKeys.users() })
      void queryClient.invalidateQueries({ queryKey: adminKeys.changeLogs() })
      // 자기 자신을 해제했으면 헤더의 관리자 메뉴와 이 페이지 접근이 바뀐다.
      void queryClient.invalidateQueries({ queryKey: meKeys.me })
    },
  })
}

export function useChangeLogsQuery() {
  return useQuery({ queryKey: adminKeys.changeLogs(), queryFn: getChangeLogs })
}
