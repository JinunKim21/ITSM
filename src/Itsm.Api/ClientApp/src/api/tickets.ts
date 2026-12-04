import { keepPreviousData, useMutation, useQuery, useQueryClient } from "@tanstack/react-query"
import { apiFetch, buildQueryString } from "./client"
import type {
  AddAssigneeRequest,
  AddObserverRequest,
  CommentDto,
  CreateCommentRequest,
  CreateTicketRequest,
  TicketDetailDto,
  TicketListQuery,
  TicketListResponse,
  UpdateTicketRequest,
  UpdateTicketStatusRequest,
} from "./types"

// =====================================================================
// 순수 API 함수 (fetch 래퍼) — 훅과 분리해서 훅 없이도 재사용 가능하게 유지.
// =====================================================================

export function listTickets(query: TicketListQuery): Promise<TicketListResponse> {
  const qs = buildQueryString({
    status: query.status.join(","),
    priority: query.priority.join(","),
    type: query.type.join(","),
    assigneeId: query.assigneeId,
    pingPongOnly: query.pingPongOnly ? true : undefined,
    slaState: query.slaState,
    search: query.search,
    groupBy: query.groupBy,
    sortBy: query.sortBy,
    sortDir: query.sortDir,
    page: query.page,
    pageSize: query.pageSize,
  })
  return apiFetch<TicketListResponse>(`/api/tickets${qs}`)
}

export function getTicket(id: number): Promise<TicketDetailDto> {
  return apiFetch<TicketDetailDto>(`/api/tickets/${id}`)
}

export function createTicket(body: CreateTicketRequest): Promise<TicketDetailDto> {
  return apiFetch<TicketDetailDto>(`/api/tickets`, { method: "POST", body })
}

export function updateTicket(id: number, body: UpdateTicketRequest): Promise<TicketDetailDto> {
  return apiFetch<TicketDetailDto>(`/api/tickets/${id}`, { method: "PATCH", body })
}

export function updateTicketStatus(id: number, body: UpdateTicketStatusRequest): Promise<TicketDetailDto> {
  return apiFetch<TicketDetailDto>(`/api/tickets/${id}/status`, { method: "PATCH", body })
}

export function addAssignee(id: number, body: AddAssigneeRequest): Promise<TicketDetailDto> {
  return apiFetch<TicketDetailDto>(`/api/tickets/${id}/assignees`, { method: "POST", body })
}

export function removeAssignee(id: number, userId: number): Promise<TicketDetailDto> {
  return apiFetch<TicketDetailDto>(`/api/tickets/${id}/assignees/${userId}`, { method: "DELETE" })
}

export function addObserver(id: number, body: AddObserverRequest): Promise<TicketDetailDto> {
  return apiFetch<TicketDetailDto>(`/api/tickets/${id}/observers`, { method: "POST", body })
}

export function removeObserver(id: number, userId: number): Promise<TicketDetailDto> {
  return apiFetch<TicketDetailDto>(`/api/tickets/${id}/observers/${userId}`, { method: "DELETE" })
}

export function listComments(ticketId: number): Promise<CommentDto[]> {
  return apiFetch<CommentDto[]>(`/api/tickets/${ticketId}/comments`)
}

export function createComment(ticketId: number, body: CreateCommentRequest): Promise<CommentDto> {
  return apiFetch<CommentDto>(`/api/tickets/${ticketId}/comments`, { method: "POST", body })
}

/** GET /api/tickets/export — 스텁(501). 성공적으로 다운로드되는 경우는 아직 없다. */
export function exportTickets(format: "xlsx" | "csv"): Promise<unknown> {
  return apiFetch(`/api/tickets/export${buildQueryString({ format })}`)
}

/** GET /api/tickets/export/powerbi — 스텁(501). */
export function exportTicketsPowerBi(): Promise<unknown> {
  return apiFetch(`/api/tickets/export/powerbi`)
}

// =====================================================================
// TanStack Query 훅
// 지금은 GET /api/tickets를 그대로 호출하지만, 나중에 SignalR로 실시간 갱신을
// 붙일 때 이 훅의 내부(예: refetchInterval → invalidateQueries on socket event)만
// 바꾸면 되도록 컴포넌트에서는 훅 인터페이스만 바라보게 한다.
// =====================================================================

export const ticketKeys = {
  all: ["tickets"] as const,
  list: (query: TicketListQuery) => [...ticketKeys.all, "list", query] as const,
  detail: (id: number) => [...ticketKeys.all, "detail", id] as const,
  comments: (id: number) => [...ticketKeys.all, "comments", id] as const,
}

export function useTicketsQuery(query: TicketListQuery) {
  return useQuery({
    queryKey: ticketKeys.list(query),
    queryFn: () => listTickets(query),
    placeholderData: keepPreviousData,
    // 폴링 기반 실시간성 확보 (추후 SignalR로 대체 예정 — CLAUDE.md TODO 참고).
    refetchInterval: 30_000,
  })
}

export function useTicketQuery(id: number | null) {
  return useQuery({
    queryKey: ticketKeys.detail(id ?? -1),
    queryFn: () => getTicket(id as number),
    enabled: id !== null,
  })
}

export function useUpdateTicketMutation(id: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: UpdateTicketRequest) => updateTicket(id, body),
    onSuccess: (detail) => {
      queryClient.setQueryData(ticketKeys.detail(id), detail)
      void queryClient.invalidateQueries({ queryKey: ticketKeys.all })
    },
  })
}

export function useUpdateTicketStatusMutation(id: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: UpdateTicketStatusRequest) => updateTicketStatus(id, body),
    onSuccess: (detail) => {
      queryClient.setQueryData(ticketKeys.detail(id), detail)
      void queryClient.invalidateQueries({ queryKey: ticketKeys.all })
    },
  })
}

export function useAddAssigneeMutation(id: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: AddAssigneeRequest) => addAssignee(id, body),
    onSuccess: (detail) => {
      queryClient.setQueryData(ticketKeys.detail(id), detail)
      void queryClient.invalidateQueries({ queryKey: ticketKeys.all })
    },
  })
}

export function useRemoveAssigneeMutation(id: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (userId: number) => removeAssignee(id, userId),
    onSuccess: (detail) => {
      queryClient.setQueryData(ticketKeys.detail(id), detail)
      void queryClient.invalidateQueries({ queryKey: ticketKeys.all })
    },
  })
}

export function useAddObserverMutation(id: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: AddObserverRequest) => addObserver(id, body),
    onSuccess: (detail) => {
      queryClient.setQueryData(ticketKeys.detail(id), detail)
      void queryClient.invalidateQueries({ queryKey: ticketKeys.all })
    },
  })
}

export function useRemoveObserverMutation(id: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (userId: number) => removeObserver(id, userId),
    onSuccess: (detail) => {
      queryClient.setQueryData(ticketKeys.detail(id), detail)
      void queryClient.invalidateQueries({ queryKey: ticketKeys.all })
    },
  })
}

export function useCreateCommentMutation(ticketId: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: CreateCommentRequest) => createComment(ticketId, body),
    onSuccess: () => {
      // 댓글은 TicketDetailDto.timeline에 병합되어 내려오므로 상세를 다시 받아온다.
      void queryClient.invalidateQueries({ queryKey: ticketKeys.detail(ticketId) })
    },
  })
}

export function useCreateTicketMutation() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: CreateTicketRequest) => createTicket(body),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ticketKeys.all })
    },
  })
}
