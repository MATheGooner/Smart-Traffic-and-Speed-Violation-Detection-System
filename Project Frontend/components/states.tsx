import { AlertTriangle, Inbox, RefreshCw } from "lucide-react"
import { Button } from "@/components/ui/button"
import { Skeleton } from "@/components/ui/skeleton"
import type { Live } from "@/lib/use-live"

export function PageHeader({ title, text, children }: { title: string; text: string; children?: React.ReactNode }) {
  return (
    <div className="mb-6 flex flex-wrap items-end justify-between gap-3">
      <div>
        <h1 className="text-2xl font-semibold tracking-tight">{title}</h1>
        <p className="mt-1 text-sm text-muted-foreground">{text}</p>
      </div>
      {children}
    </div>
  )
}

export function EmptyState({ title, text }: { title: string; text?: string }) {
  return (
    <div className="flex flex-col items-center gap-2 px-4 py-10 text-center">
      <Inbox className="h-7 w-7 text-muted-foreground" aria-hidden />
      <p className="font-medium">{title}</p>
      {text && <p className="max-w-md text-sm text-muted-foreground">{text}</p>}
    </div>
  )
}

function Problem({ error, stale, reload }: { error: string; stale: boolean; reload: () => void }) {
  return (
    <div role="alert" className="flex flex-wrap items-center gap-3 rounded-md border border-destructive/40 p-3 text-sm">
      <AlertTriangle className="h-4 w-4 shrink-0 text-destructive" aria-hidden />
      <span className="min-w-0 flex-1">
        {error} {stale && "Showing the last data received."}
      </span>
      <Button variant="outline" size="sm" onClick={reload}>
        <RefreshCw aria-hidden /> Try again
      </Button>
    </div>
  )
}

/**
 * Shows exactly one honest state: loading, failed, or data. If a refresh fails, the last
 * real data stays visible below the error.
 */
export function Loaded<T>({
  live,
  height = "h-40",
  children,
}: {
  live: Live<T>
  height?: string
  children: (data: T) => React.ReactNode
}) {
  return (
    <div className="space-y-3" aria-busy={live.loading}>
      {live.error && <Problem error={live.error} stale={live.data !== null} reload={live.reload} />}
      {live.data !== null
        ? children(live.data)
        : !live.error && (
            <div role="status">
              <span className="sr-only">Loading…</span>
              <Skeleton className={`w-full ${height}`} />
            </div>
          )}
    </div>
  )
}
