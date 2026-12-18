import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query"
import { apiFetch } from "@/shared/api/client"
import type { CreateSavedViewRequest, SavedViewDto } from "./types"

/** 내(현재 로그인 사용자) 저장된 뷰. 소유자는 서버가 정한다. */
export function listSavedViews(): Promise<SavedViewDto[]> {
  return apiFetch<SavedViewDto[]>(`/api/saved-views`)
}

export function createSavedView(body: CreateSavedViewRequest): Promise<SavedViewDto> {
  return apiFetch<SavedViewDto>(`/api/saved-views`, { method: "POST", body })
}

/** 내 뷰 삭제 (204). 남의 뷰·없는 뷰는 404. */
export function deleteSavedView(id: number): Promise<void> {
  return apiFetch<void>(`/api/saved-views/${id}`, { method: "DELETE" })
}

export const savedViewKeys = {
  // 로그인 사용자가 바뀌면 페이지가 새로 로드되므로 사용자 id를 키에 넣지 않는다.
  list: () => ["saved-views"] as const,
}

export function useSavedViewsQuery() {
  return useQuery({
    queryKey: savedViewKeys.list(),
    queryFn: listSavedViews,
  })
}

export function useCreateSavedViewMutation() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: CreateSavedViewRequest) => createSavedView(body),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: savedViewKeys.list() })
    },
  })
}

export function useDeleteSavedViewMutation() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: number) => deleteSavedView(id),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: savedViewKeys.list() })
    },
  })
}
