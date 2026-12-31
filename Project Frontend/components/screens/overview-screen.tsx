"use client"

import Link from "next/link"
import { useState } from "react"
import { ControllerNotice } from "@/components/controller-notice"
import { DeviceList } from "@/components/device-list"
import { EvidenceImage } from "@/components/evidence-image"
import { LaneGrid } from "@/components/lane-card"
import { EmptyState, Loaded, PageHeader } from "@/components/states"
import { TrafficLines } from "@/components/charts"
import { useSystem } from "@/components/use-system"
import { ViolationDetails } from "@/components/violation-details"
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { formatDateTime, formatNumber, formatSpeed } from "@/lib/format"
import { bucketReport, totals } from "@/lib/reports"
import type { Report, Violation, ViolationsPage } from "@/lib/types"
import { useLive } from "@/lib/use-live"
import { useDayRange } from "@/components/use-range"

function Stat({ label, value, note }: { label: string; value: string; note: string }) {
  return (
    <Card className="p-4">
      <p className="text-sm text-muted-foreground">{label}</p>
      <p className="mt-1 text-2xl font-semibold tracking-tight">{value}</p>
      <p className="mt-1 text-xs text-muted-foreground">{note}</p>
    </Card>
  )
}

export function OverviewScreen() {
  const { status, system, names } = useSystem()
  const range = useDayRange(1)
  const report = useLive<Report>(`/api/traffic/reports?from=${range.from}&to=${range.to}`, 60_000)
  const recent = useLive<ViolationsPage>("/api/traffic/violations?pageSize=5", 15_000)
  const [selected, setSelected] = useState<Violation | null>(null)

  const online = system.devices.filter((d) => d.health === "online").length
  const active = system.lanes.find((l) => l.light === "green" || l.light === "yellow")
  const day = report.data && totals(report.data)

  return (
    <>
      <PageHeader title="Overview" text="Live signals, traffic and violations across the four lanes." />
      <div className="space-y-6">
        <Loaded live={status} height="h-56">
          {() => (
            <div className="space-y-4">
              <ControllerNotice system={system} />
              <LaneGrid lanes={system.lanes} />
            </div>
          )}
        </Loaded>

        <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
          <Stat
            label="Now serving"
            value={system.controllerOnline ? (active?.name ?? "All red") : "Unknown"}
            note={system.controller ? `Cycle ${formatNumber(system.controller.cycle)}` : "No live report"}
          />
          <Stat
            label="Vehicles"
            value={day?.arrivals == null ? "–" : formatNumber(day.arrivals)}
            note={day && day.arrivals === null ? "No records in the last 24 hours" : "Counted in the last 24 hours"}
          />
          <Stat
            label="Violations"
            value={day ? formatNumber(day.violations) : "–"}
            note={
              day?.highestSpeed == null ? "In the last 24 hours" : `Last 24 hours, highest ${formatSpeed(day.highestSpeed)}`
            }
          />
          <Stat
            label="Devices online"
            value={status.data ? `${online} of ${system.devices.length}` : "–"}
            note="From the devices' own reports"
          />
        </div>

        <div className="grid gap-6 xl:grid-cols-3">
          <Card className="xl:col-span-2">
            <CardHeader>
              <CardTitle>Vehicles per hour</CardTitle>
              <CardDescription>Last 24 hours, by lane. Gaps mean no records.</CardDescription>
            </CardHeader>
            <CardContent>
              <Loaded live={report} height="h-72">
                {(data) =>
                  data.traffic.length === 0 ? (
                    <EmptyState title="No traffic recorded in the last 24 hours" />
                  ) : (
                    <TrafficLines buckets={bucketReport(data, "hour")} names={names} label="Vehicles per hour for each lane. The same data is in the Reports table." />
                  )
                }
              </Loaded>
            </CardContent>
          </Card>
          <Card>
            <CardHeader>
              <CardTitle>Devices</CardTitle>
            </CardHeader>
            <CardContent>
              <Loaded live={status}>{() => <DeviceList devices={system.devices} />}</Loaded>
            </CardContent>
          </Card>
        </div>

        <Card>
          <CardHeader className="flex-row items-center justify-between">
            <CardTitle>Recent violations</CardTitle>
            <Link href="/violations" className="text-sm font-medium text-primary hover:underline">
              See all
            </Link>
          </CardHeader>
          <CardContent>
            <Loaded live={recent}>
              {(data) =>
                data.violations.length === 0 ? (
                  <EmptyState title="No violations recorded" />
                ) : (
                  <ul className="divide-y">
                    {data.violations.map((v) => (
                      <li key={v.id}>
                        <button
                          onClick={() => setSelected(v)}
                          className="flex w-full items-center gap-4 rounded-md py-2.5 text-left hover:bg-accent focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
                        >
                          <EvidenceImage url={v.images[0]?.imageUrl} alt="" className="h-12 w-16 shrink-0" />
                          <span className="min-w-0 flex-1">
                            <span className="block font-medium">{v.laneName}</span>
                            <span className="block truncate text-sm text-muted-foreground">{formatDateTime(v.violationTime)}</span>
                          </span>
                          <span className="font-semibold">{formatSpeed(v.speed)}</span>
                        </button>
                      </li>
                    ))}
                  </ul>
                )
              }
            </Loaded>
          </CardContent>
        </Card>
      </div>
      <ViolationDetails violation={selected} onClose={() => setSelected(null)} />
    </>
  )
}
