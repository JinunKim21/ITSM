import "i18next"
import type { en } from "./locales/en"

// t("...") 키 자동완성·검사. 키의 기준은 영어 파일(en.ts).
declare module "i18next" {
  interface CustomTypeOptions {
    defaultNS: "translation"
    resources: { translation: typeof en }
  }
}
