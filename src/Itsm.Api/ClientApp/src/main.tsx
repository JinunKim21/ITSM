import { StrictMode } from "react"
import { createRoot } from "react-dom/client"
import { BrowserRouter } from "react-router-dom"
import { Provider } from "react-redux"
import { QueryClient, QueryClientProvider } from "@tanstack/react-query"
import { TooltipProvider } from "@/components/ui/tooltip"
import { Toaster } from "@/components/ui/sonner"
import { ConfirmProvider } from "@/shared/components/confirm/ConfirmProvider"
import { ErrorBoundary } from "@/shared/components/ErrorBoundary"
import { installGlobalErrorReporting } from "@/shared/lib/errorReport"
import { AppErrorPage } from "@/app/AppErrorPage"
import { store } from "@/app/store"
import "@/shared/i18n" // 다국어 초기화 — 다른 모듈보다 먼저(언어 결정 + <html lang>)
import { LanguageRoot } from "@/shared/i18n/LanguageRoot"
import "./index.css"
import App from "./App.tsx"

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      retry: 1,
      staleTime: 10_000,
    },
  },
})

installGlobalErrorReporting()

createRoot(document.getElementById("root")!).render(
  <StrictMode>
    <ErrorBoundary fallback={({ errorId }) => <AppErrorPage errorId={errorId} />}>
      <Provider store={store}>
        <QueryClientProvider client={queryClient}>
          <LanguageRoot>
            <TooltipProvider>
              <ConfirmProvider>
                <BrowserRouter>
                  <App />
                </BrowserRouter>
              </ConfirmProvider>
              <Toaster position="bottom-center" />
            </TooltipProvider>
          </LanguageRoot>
        </QueryClientProvider>
      </Provider>
    </ErrorBoundary>
  </StrictMode>,
)
