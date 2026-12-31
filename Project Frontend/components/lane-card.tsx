import { AlertTriangle } from "lucide-react"
import { Card } from "@/components/ui/card"
import type { LaneView, Light } from "@/lib/system"
import { formatNumber } from "@/lib/format"
import { cn } from "@/lib/utils"

const LAMPS: { light: Light; on: string }[] = [
  { light: "red", on: "bg-[#dc3c3d]" },
  { light: "yellow", on: "bg-[#fbb315]" },
  { light: "green", on: "bg-[#0aac23]" },
]
const LABEL: Record<Light, string> = { red: "Red", yellow: "Yellow", green: "Green", unknown: "Unknown" }

export function TrafficLight({ light }: { light: Light }) {
  return (
    <span aria-hidden className="flex flex-col gap-1.5 rounded-lg bg-neutral-800 p-2 dark:bg-black">
      {LAMPS.map((lamp) => (
        <span key={lamp.light} className={cn("h-4 w-4 rounded-full", lamp.light === light ? lamp.on : "bg-neutral-600/60")} />
      ))}
    </span>
  )
}

function Figure({ label, value }: { label: string; value: number | null }) {
  return (
    <div>
      <dt className="text-xs text-muted-foreground">{label}</dt>
      <dd className="text-xl font-semibold">{value === null ? "–" : formatNumber(value)}</dd>
    </div>
  )
}

export function LaneCard({ lane }: { lane: LaneView }) {
  return (
    <Card className="p-4" role="group" aria-label={lane.name}>
      <div className="flex gap-4">
        <TrafficLight light={lane.light} />
        <div className="min-w-0 flex-1">
          <h3 className="truncate font-semibold" title={lane.name}>
            {lane.name}
          </h3>
          <p className="text-sm text-muted-foreground">
            Signal: <span className="font-medium text-foreground">{LABEL[lane.light]}</span>
          </p>
          <p className="text-sm text-muted-foreground">
            Priority: <span className="font-medium text-foreground">{lane.rank === null ? "Unknown" : `${lane.rank} of 4`}</span>
          </p>
        </div>
      </div>
      <dl className="mt-4 grid grid-cols-2 gap-3 border-t pt-3">
        <Figure label="Vehicles, this ranking" value={lane.cycleCount} />
        <Figure label="New, for next ranking" value={lane.pendingCount} />
      </dl>
      {lane.problems.map((problem) => (
        <p key={problem} className="mt-3 flex items-start gap-2 text-sm text-warning">
          <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0" aria-hidden />
          {problem}
        </p>
      ))}
    </Card>
  )
}

/** Four lanes, or a clear statement that their state is not known right now. */
export function LaneGrid({ lanes }: { lanes: LaneView[] }) {
  return (
    <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
      {lanes.map((lane) => (
        <LaneCard key={lane.id} lane={lane} />
      ))}
    </div>
  )
}
