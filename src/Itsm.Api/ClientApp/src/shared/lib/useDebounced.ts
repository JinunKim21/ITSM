import { useEffect, useState } from "react"

/** 값이 ms 동안 바뀌지 않으면 그 값을 돌려준다 — 입력할 때마다 서버를 부르지 않게(사람 검색 등). */
export function useDebounced<T>(value: T, ms: number): T {
  const [debounced, setDebounced] = useState(value)
  useEffect(() => {
    const id = setTimeout(() => setDebounced(value), ms)
    return () => clearTimeout(id)
  }, [value, ms])
  return debounced
}
