import { apiFetch, buildQueryString } from "@/shared/api/client"

// 내보내기 — 백엔드 Features/Export/ExportController.cs와 짝. 둘 다 아직 501 스텁.

/** GET /api/tickets/export — 스텁(501). 성공적으로 다운로드되는 경우는 아직 없다. */
export function exportTickets(format: "xlsx" | "csv"): Promise<unknown> {
  return apiFetch(`/api/tickets/export${buildQueryString({ format })}`)
}

/** GET /api/tickets/export/powerbi — 스텁(501). */
export function exportTicketsPowerBi(): Promise<unknown> {
  return apiFetch(`/api/tickets/export/powerbi`)
}
