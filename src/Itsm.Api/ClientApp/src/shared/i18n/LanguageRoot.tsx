import type { ReactNode } from "react"
import { useTranslation } from "react-i18next"

/**
 * 언어가 바뀌면 앱 전체를 새로 그린다(key 교체) — 컴포넌트마다 useTranslation을 쓰지 않고 t()만 불러도 바뀐 언어가 반영되게.
 * 서버 데이터 캐시(TanStack Query)·Redux는 바깥에 있어 유지되고, 주소(URL)도 그대로다. 화면 안의 입력 중 상태는 초기화된다.
 */
export function LanguageRoot({ children }: { children: ReactNode }) {
  const { i18n } = useTranslation()
  return (
    <div key={i18n.language} className="contents">
      {children}
    </div>
  )
}
