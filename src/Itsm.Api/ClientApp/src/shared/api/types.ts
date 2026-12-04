// 여러 기능이 함께 쓰는 enum 타입. 백엔드 Domain/Enums.cs와 짝을 이룬다.
// enum은 JsonStringEnumConverter 등록에 따라 전부 문자열로 직렬화된다 (Program.cs 참고).
// 기능별 DTO 타입은 각 features/<기능>/types.ts에 있다 (백엔드 Features/<기능>/*Dtos.cs와 짝).

export type TicketType = "Hardware" | "Account" | "Software" | "Network"
export type TicketPriority = "Normal" | "Urgent"
export type TicketStatus =
  | "Received"
  | "Triage"
  | "InProgress"
  | "Resolved"
  | "Reopened"
  | "Closed"
export type PingPongReason = "UserReply" | "VendorCheck" | "ConditionChange" | "Question"
