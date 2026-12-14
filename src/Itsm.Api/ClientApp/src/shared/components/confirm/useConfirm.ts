import { createContext, useContext } from "react"

// window.confirm / window.prompt 대신 쓰는 앱 공용 확인·입력 창(shadcn AlertDialog).
// 브라우저 기본 창은 "localhost:5173 내용:" 같은 문구가 붙고 앱 디자인과 달라서 바꿨다.
// 사용: const confirm = useConfirm(); if (!(await confirm({ title: "..." }))) return
// 화면은 main.tsx의 <ConfirmProvider>가 그린다.

export interface ConfirmOptions {
  title: string
  description?: string
  confirmText?: string
  cancelText?: string
  /** 되돌리기 어려운 작업(삭제·권한 해제·변경 버리기)이면 확인 버튼을 빨갛게 */
  destructive?: boolean
}

export interface PromptOptions {
  title: string
  description?: string
  label?: string
  defaultValue?: string
  placeholder?: string
  confirmText?: string
  cancelText?: string
  maxLength?: number
}

export interface ConfirmApi {
  confirm: (options: ConfirmOptions) => Promise<boolean>
  /** 확인하면 입력값(앞뒤 공백 제거, 빈 값이면 확인 불가), 취소하면 null */
  prompt: (options: PromptOptions) => Promise<string | null>
}

export const ConfirmContext = createContext<ConfirmApi | null>(null)

function useConfirmApi(): ConfirmApi {
  const api = useContext(ConfirmContext)
  if (!api) throw new Error("ConfirmProvider 안에서만 쓸 수 있어요.")
  return api
}

export const useConfirm = () => useConfirmApi().confirm
export const usePrompt = () => useConfirmApi().prompt
