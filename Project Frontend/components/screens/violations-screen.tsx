"use client"

import { useState } from "react"
import { ChevronLeft, ChevronRight } from "lucide-react"
import { EvidenceImage } from "@/components/evidence-image"
import { EmptyState, Loaded, PageHeader } from "@/components/states"
import { useLaneNames } from "@/components/use-system"
import { ViolationDetails } from "@/components/violation-details"
import { Button } from "@/components/ui/button"
import { Card } from "@/components/ui/card"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { NativeSelect } from "@/components/ui/native-select"
import { formatDateTime, formatNumber, formatSpeed } from "@/lib/format"
import { LANE_IDS, type Violation, type ViolationsPage } from "@/lib/types"
import { useLive } from "@/lib/use-live"

const PAGE_SIZE = 20
export const NO_FILTERS = { lane: "", from: "", to: "", speed: "", sort: "time-desc" }
export type Filters = typeof NO_FILTERS

/** Lower bound included, upper bound excluded, so every speed fits exactly one range. */
const SPEED_RANGES = [
  { value: "0-25", label: "Below 25 km/h" },
  { value: "25-30", label: "25 to below 30 km/h" },
  { value: "30-40", label: "30 to below 40 km/h" },
  { value: "40-", label: "40 km/h and above" },
]

export function violationsUrl(filters: Filters, page: number): string {
  const query = new URLSearchParams({ page: String(page), pageSize: String(PAGE_SIZE) })
  if (filters.lane) query.set("laneId", filters.lane)
  // The date inputs mean days in the viewer's own time zone.
  if (filters.from) query.set("from", new Date(`${filters.from}T00:00:00`).toISOString())
  if (filters.to) {
    const end = new Date(`${filters.to}T00:00:00`)
    end.setDate(end.getDate() + 1)
    query.set("to", end.toISOString())
  }
  const [min, max] = filters.speed.split("-")
  if (min) query.set("minSpeed", min)
  if (max) query.set("maxSpeed", max)
  const [sort, direction] = filters.sort.split("-")
  query.set("sort", sort)
  query.set("ascending", String(direction === "asc"))
  return `/api/traffic/violations?${query}`
}

export function ViolationsScreen() {
  const [filters, setFilters] = useState(NO_FILTERS)
  const [page, setPage] = useState(1)
  const [selected, setSelected] = useState<Violation | null>(null)
  const { names } = useLaneNames()
  const live = useLive<ViolationsPage>(violationsUrl(filters, page), 20_000)
  const filtered = Boolean(filters.lane || filters.from || filters.to || filters.speed)

  const field = (key: keyof Filters) => ({
    id: key,
    value: filters[key],
    onChange: (e: React.ChangeEvent<HTMLInputElement | HTMLSelectElement>) => {
      setFilters({ ...filters, [key]: e.target.value })
      setPage(1)
    },
  })

  return (
    <>
      <PageHeader title="Violations" text="Vehicles measured above the 20 km/h limit, with their photographs." />
      <Card className="mb-4 p-4">
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-5">
          <div className="space-y-1.5">
            <Label htmlFor="lane">Lane</Label>
            <NativeSelect {...field("lane")}>
              <option value="">All lanes</option>
              {LANE_IDS.map((id) => (
                <option key={id} value={id}>
                  {names[id]}
                </option>
              ))}
            </NativeSelect>
          </div>
          <div className="space-y-1.5">
            <Label htmlFor="from">From</Label>
            <Input type="date" max={filters.to || undefined} {...field("from")} />
          </div>
          <div className="space-y-1.5">
            <Label htmlFor="to">To</Label>
            <Input type="date" min={filters.from || undefined} {...field("to")} />
          </div>
          <div className="space-y-1.5">
            <Label htmlFor="speed">Speed</Label>
            <NativeSelect {...field("speed")}>
              <option value="">All speeds</option>
              {SPEED_RANGES.map((r) => (
                <option key={r.value} value={r.value}>
                  {r.label}
                </option>
              ))}
            </NativeSelect>
          </div>
          <div className="space-y-1.5">
            <Label htmlFor="sort">Sort by</Label>
            <NativeSelect {...field("sort")}>
              <option value="time-desc">Newest first</option>
              <option value="time-asc">Oldest first</option>
              <option value="speed-desc">Fastest first</option>
              <option value="speed-asc">Slowest first</option>
            </NativeSelect>
          </div>
        </div>
        {filtered && (
          <Button
            variant="ghost"
            size="sm"
            className="mt-3"
            onClick={() => {
              setFilters({ ...NO_FILTERS, sort: filters.sort })
              setPage(1)
            }}
          >
            Clear filters
          </Button>
        )}
      </Card>

      <Loaded live={live} height="h-96">
        {(data) => {
          if (data.total === 0) {
            return (
              <Card>
                <EmptyState
                  title={filtered ? "No violations match these filters" : "No violations recorded"}
                  text={filtered ? undefined : "Violations appear here as soon as the devices report them."}
                />
              </Card>
            )
          }
          const pages = Math.ceil(data.total / data.pageSize)
          return (
            <Card>
              <ul className="divide-y">
                {data.violations.map((v) => (
                  <li key={v.id}>
                    <button
                      onClick={() => setSelected(v)}
                      className="flex w-full items-center gap-4 p-4 text-left hover:bg-accent focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-inset focus-visible:ring-ring"
                    >
                      <EvidenceImage url={v.images[0]?.imageUrl} alt="" className="h-16 w-20 shrink-0" />
                      <span className="grid min-w-0 flex-1 gap-1 sm:grid-cols-3 sm:items-center sm:gap-4">
                        <span>
                          <span className="block font-medium">{v.laneName}</span>
                          <span className="block text-xs text-muted-foreground">
                            {v.images.length === 1 ? "1 photo" : `${v.images.length} photos`}
                          </span>
                        </span>
                        <span className="text-sm">
                          {formatDateTime(v.violationTime)}
                          {!v.violationTimeFromDevice && <span className="text-muted-foreground"> (received)</span>}
                        </span>
                        <span className="sm:text-right">
                          <span className="font-semibold">{formatSpeed(v.speed)}</span>
                          <span className="block text-xs text-muted-foreground">Limit {v.speedLimit} km/h</span>
                        </span>
                      </span>
                    </button>
                  </li>
                ))}
              </ul>
              <div className="flex flex-wrap items-center justify-between gap-3 border-t p-4 text-sm">
                <p className="text-muted-foreground">
                  {formatNumber(data.total)} {data.total === 1 ? "violation" : "violations"}, page {data.page} of {pages}
                </p>
                <div className="flex gap-2">
                  <Button variant="outline" size="sm" disabled={page <= 1} onClick={() => setPage(page - 1)}>
                    <ChevronLeft aria-hidden /> Previous
                  </Button>
                  <Button variant="outline" size="sm" disabled={page >= pages} onClick={() => setPage(page + 1)}>
                    Next <ChevronRight aria-hidden />
                  </Button>
                </div>
              </div>
            </Card>
          )
        }}
      </Loaded>
      <ViolationDetails violation={selected} onClose={() => setSelected(null)} />
    </>
  )
}
