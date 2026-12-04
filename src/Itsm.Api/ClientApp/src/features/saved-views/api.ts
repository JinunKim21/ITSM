import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query"
import { apiFetch, buildQueryString } from "@/shared/api/client"
import type { CreateSavedViewRequest, SavedViewDto } from "./types"

export function listSavedViews(ownerUserId: number): Promise<SavedViewDto[]> {
  return apiFetch<SavedViewDto[]>(`/api/saved-views${buildQueryString({ ownerUserId })}`)
}

export function createSavedView(body: CreateSavedViewRequest): Promise<SavedViewDto> {
  return apiFetch<SavedViewDto>(`/api/saved-views`, { method: "POST", body })
}

export const savedViewKeys = {
  list: (ownerUserId: number) => ["saved-views", ownerUserId] as const,
}

export function useSavedViewsQuery(ownerUserId: number) {
  return useQuery({
    queryKey: savedViewKeys.list(ownerUserId),
    queryFn: () => listSavedViews(ownerUserId),
  })
}

export function useCreateSavedViewMutation(ownerUserId: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: CreateSavedViewRequest) => createSavedView(body),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: savedViewKeys.list(ownerUserId) })
    },
  })
}
