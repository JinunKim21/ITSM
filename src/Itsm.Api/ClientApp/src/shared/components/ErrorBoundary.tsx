import { Component, type ErrorInfo, type ReactNode } from "react"
import { newErrorId, reportError } from "@/shared/lib/errorReport"

interface Props {
  children: ReactNode
  /** 오류가 났을 때 대신 그릴 화면. retry()는 원래 화면을 다시 그려 본다. */
  fallback: (error: { errorId: string; retry: () => void }) => ReactNode
  /** 이 값이 바뀌면 오류 상태를 풀고 원래 화면을 다시 그린다(예: 다른 티켓으로 이동). */
  resetKey?: unknown
}

/**
 * 안쪽 화면을 그리다 난 오류를 받아 fallback을 보여 준다 — 없으면 React가 앱 전체를 지워 흰 화면이 된다.
 * 오류는 서버 로그에도 남긴다. (React가 이 기능을 클래스 컴포넌트로만 제공한다.)
 */
export class ErrorBoundary extends Component<Props, { errorId: string | null }> {
  state = { errorId: null as string | null }

  static getDerivedStateFromError() {
    return { errorId: newErrorId() }
  }

  componentDidCatch(error: unknown, info: ErrorInfo) {
    reportError(error, this.state.errorId ?? undefined, info.componentStack ?? "-")
  }

  componentDidUpdate(prev: Props) {
    if (this.state.errorId && prev.resetKey !== this.props.resetKey) this.retry()
  }

  retry = () => this.setState({ errorId: null })

  render() {
    const { errorId } = this.state
    return errorId ? this.props.fallback({ errorId, retry: this.retry }) : this.props.children
  }
}
