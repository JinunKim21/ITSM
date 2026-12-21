import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query"
import { apiFetch } from "@/shared/api/client"
import { ticketKeys } from "@/shared/api/queryKeys"
import type { ClassificationItemDto, ClassificationKind, ClassificationsDto } from "./types"

// 티켓 분류(시스템·카테고리) — 백엔드 Features/Classification/ClassificationController.cs와 짝.
// 조회는 누구나(새 티켓·필터·상세), 추가·수정·순서는 관리자만.

export const classificationKeys = {
  all: ["classifications"] as const,
}

export const getClassifications = () => apiFetch<ClassificationsDto>(`/api/classifications`)

export const createClassification = (kind: ClassificationKind, name: string) =>
  apiFetch<ClassificationItemDto>(`/api/admin/classifications/${kind}`, { method: "POST", body: { name } })

export const updateClassification = (kind: ClassificationKind, id: number, body: { name: string; isActive: boolean }) =>
  apiFetch<ClassificationItemDto>(`/api/admin/classifications/${kind}/${id}`, { method: "PUT", body })

export const reorderClassifications = (kind: ClassificationKind, ids: number[]) =>
  apiFetch<ClassificationItemDto[]>(`/api/admin/classifications/${kind}/order`, { method: "PUT", body: { ids } })

/** 사용 안 함 항목까지 전부, 관리자가 정한 순서대로. 자주 바뀌지 않으므로 5분 동안 다시 묻지 않는다. */
export function useClassificationsQuery() {
  return useQuery({ queryKey: classificationKeys.all, queryFn: getClassifications, staleTime: 5 * 60_000 })
}

/** 관리자 편집 뒤: 분류 목록·변경 이력(관리자)·SLA 정책(카테고리 추가 시 행이 생김)·티켓(이름이 목록·상세에 보임)을 새로 읽는다. */
function useInvalidateAfterEdit() {
  const queryClient = useQueryClient()
  return () => {
    void queryClient.invalidateQueries({ queryKey: classificationKeys.all })
    void queryClient.invalidateQueries({ queryKey: ["admin"] })
    void queryClient.invalidateQueries({ queryKey: ticketKeys.all })
  }
}

export function useCreateClassificationMutation(kind: ClassificationKind) {
  const invalidate = useInvalidateAfterEdit()
  return useMutation({ mutationFn: (name: string) => createClassification(kind, name), onSuccess: invalidate })
}

export function useUpdateClassificationMutation(kind: ClassificationKind) {
  const invalidate = useInvalidateAfterEdit()
  return useMutation({
    mutationFn: ({ id, name, isActive }: { id: number; name: string; isActive: boolean }) =>
      updateClassification(kind, id, { name, isActive }),
    onSuccess: invalidate,
  })
}

export function useReorderClassificationsMutation(kind: ClassificationKind) {
  const invalidate = useInvalidateAfterEdit()
  return useMutation({ mutationFn: (ids: number[]) => reorderClassifications(kind, ids), onSuccess: invalidate })
}
