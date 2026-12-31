import type { DensityRow, Report } from "@/lib/types"
import { LANE_IDS } from "@/lib/types"

export type BucketSize = "hour" | "day"

export interface Bucket {
  start: number
  label: string
  /** Per lane. Null means no records exist, which is different from zero vehicles. */
  arrivals: Record<number, number | null>
  violations: Record<number, number>
}

const HOUR = 3_600_000

function bucketStart(time: number, size: BucketSize): number {
  const d = new Date(time)
  if (size === "hour") d.setMinutes(0, 0, 0)
  else d.setHours(0, 0, 0, 0)
  return d.getTime()
}

/** Groups by the viewer's own hours or days. Different dates never share a bucket. */
export function bucketReport(report: Report, size: BucketSize): Bucket[] {
  const buckets = new Map<number, Bucket>()
  const end = Date.parse(report.to)
  for (let t = bucketStart(Date.parse(report.from), size); t < end; ) {
    const d = new Date(t)
    buckets.set(t, {
      start: t,
      label:
        size === "hour"
          ? d.toLocaleString(undefined, { day: "numeric", month: "short", hour: "2-digit", minute: "2-digit" })
          : d.toLocaleDateString(undefined, { day: "numeric", month: "short" }),
      arrivals: Object.fromEntries(LANE_IDS.map((id) => [id, null])),
      violations: Object.fromEntries(LANE_IDS.map((id) => [id, 0])),
    })
    if (size === "hour") t += HOUR
    else t = d.setDate(d.getDate() + 1)
  }
  for (const row of report.traffic) {
    const b = buckets.get(bucketStart(Date.parse(row.hourUtc), size))
    if (b) b.arrivals[row.laneId] = (b.arrivals[row.laneId] ?? 0) + row.arrivals
  }
  for (const row of report.violations) {
    const b = buckets.get(bucketStart(Date.parse(row.hourUtc), size))
    if (b) b.violations[row.laneId] += row.violations
  }
  return Array.from(buckets.values())
}

export interface Totals {
  /** Null when there are no traffic records at all. */
  arrivals: number | null
  violations: number
  measured: number
  averageSpeed: number | null
  highestSpeed: number | null
}

export function totals(report: Report, laneId?: number): Totals {
  const traffic = report.traffic.filter((r) => laneId === undefined || r.laneId === laneId)
  const violations = report.violations.filter((r) => laneId === undefined || r.laneId === laneId)
  const measured = violations.reduce((n, r) => n + r.measured, 0)
  return {
    arrivals: traffic.length ? traffic.reduce((n, r) => n + r.arrivals, 0) : null,
    violations: violations.reduce((n, r) => n + r.violations, 0),
    measured,
    averageSpeed: measured ? violations.reduce((n, r) => n + (r.averageSpeed ?? 0) * r.measured, 0) / measured : null,
    highestSpeed: measured ? Math.max(...violations.map((r) => r.highestSpeed ?? 0)) : null,
  }
}

export function toCsv(buckets: Bucket[]): string {
  const header = ["start", ...LANE_IDS.map((id) => `lane_${id}_vehicles`), ...LANE_IDS.map((id) => `lane_${id}_violations`)]
  const rows = buckets.map((b) => [
    new Date(b.start).toISOString(),
    ...LANE_IDS.map((id) => b.arrivals[id] ?? ""),
    ...LANE_IDS.map((id) => b.violations[id]),
  ])
  return [header, ...rows].map((r) => r.join(",")).join("\r\n")
}

export interface Cycle {
  id: string
  date: string
  dateFromDevice: boolean
  lanes: Record<number, { arrivals: number; rank: number | null }>
}

/** Joins the four lane records of each signal cycle, newest first. */
export function groupCycles(rows: DensityRow[]): Cycle[] {
  const cycles = new Map<string, Cycle>()
  for (const row of rows) {
    if (row.cycleId === null || row.arrivals === null) continue
    const cycle: Cycle = cycles.get(row.cycleId) ?? {
      id: row.cycleId,
      date: row.date,
      dateFromDevice: row.dateFromDevice,
      lanes: {},
    }
    cycle.lanes[row.laneId] = { arrivals: row.arrivals, rank: row.priorityRank }
    cycles.set(row.cycleId, cycle)
  }
  return Array.from(cycles.values())
}
