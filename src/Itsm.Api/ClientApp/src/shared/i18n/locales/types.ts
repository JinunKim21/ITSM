// 언어 파일 모양 맞추기. 키의 기준은 영어(en.ts) — 영어는 단수/복수 형태(xxx_one / xxx_other)가 있어서.
// 다른 언어는 같은 키를 모두 가져야 하고(빠지면 컴파일 에러), _one은 없어도 된다(한국어는 단복수 구분 없음 → xxx_other만).

type IsPluralOne<K> = K extends `${string}_one` ? true : false

export type LocaleShape<T> = {
  [K in keyof T as IsPluralOne<K> extends true ? never : K]: T[K] extends string ? string : LocaleShape<T[K]>
} & {
  [K in keyof T as IsPluralOne<K> extends true ? K : never]?: string
}
