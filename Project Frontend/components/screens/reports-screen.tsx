"use client"

import { useState } from "react"
import { Download } from "lucide-react"
import { StackedBars } from "@/components/charts"
import { EmptyState, Loaded, PageHeader } from "@/components/states"
import { useLaneNames } from "@/components/use-system"
import { useDayRange } from "@/components/use-range"
import { Button } from "@/components/ui/button"
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { NativeSelect } from "@/components/ui/native-select"
import { formatNumber, formatSpeed } from "@/lib/format"
import { bucketReport, toCsv, totals, type Bucket } from "@/lib/reports"
import { LANE_IDS, type Report } from "@/lib/types"
import { useLive } from "@/lib/use-live"

function download(buckets: Bucket[]) {
  const url = URL.createObjectURL(new Blob([toCsv(buckets)], { type: "text/csv" }))
  const link = document.createElement("a")
  link.href = url
  link.download = "traffic-report.csv"
  link.click()
  URL.revokeObjectURL(url)
}

export function ReportsScreen() {
  const [days, setDays] = useState(7)
  const range = useDayRange(days)
  const { names } = useLaneNames()
  const live = useLive<Report>(`/api/traffic/reports?from=${range.from}&to=${range.to}`)
  const size = days <= 1 ? "hour" : "day"

  return (
    <>
      <PageHeader title="Reports" text="Totals from the records your devices have sent.">
        <NativeSelect aria-label="Period" className="w-44" value={days} onChange={(e) => setDays(Number(e.target.value))}>
          <option value={1}>Last 24 hours</option>
          <option value={7}>Last 7 days</option>
          <option value={30}>Last 30 days</option>
          <option value={90}>Last 90 days</option>
        </NativeSelect>
      </PageHeader>

      <Loaded live={live} height="h-96">
        {(report) => {
          if (report.traffic.length === 0 && report.violations.length === 0) {
            return (
              <Card>
                <EmptyState title="No records in this period" text="Choose a longer period, or check that the devices are online." />
              </Card>
            )
          }
          const buckets = bucketReport(report, size)
          const rows = [
            ...LANE_IDS.map((id) => ({ key: String(id), name: names[id], ...totals(report, id) })),
            { key: "all", name: "All lanes", ...totals(report) },
          ]
          return (
            <div className="space-y-6">
              <Card>
                <CardHeader>
                  <CardTitle>Summary</CardTitle>
                </CardHeader>
                <CardContent className="overflow-x-auto">
                  <table className="w-full min-w-[560px] text-sm">
                    <thead className="text-muted-foreground">
                      <tr className="border-b">
                        <th className="py-2 text-left font-medium">Lane</th>
                        <th className="px-2 py-2 text-right font-medium">Vehicles</th>
                        <th className="px-2 py-2 text-right font-medium">Violations</th>
                        <th className="px-2 py-2 text-right font-medium">Average violation speed</th>
                        <th className="px-2 py-2 text-right font-medium">Highest</th>
                      </tr>
                    </thead>
                    <tbody className="tabular-nums">
                      {rows.map((r) => (
                        <tr key={r.key} className="border-b last:border-0 last:font-semibold">
                          <td className="py-2">{r.name}</td>
                          <td className="px-2 py-2 text-right">{r.arrivals === null ? "No records" : formatNumber(r.arrivals)}</td>
                          <td className="px-2 py-2 text-right">{formatNumber(r.violations)}</td>
                          <td className="px-2 py-2 text-right">{r.averageSpeed === null ? "–" : formatSpeed(r.averageSpeed)}</td>
                          <td className="px-2 py-2 text-right">{r.highestSpeed === null ? "–" : formatSpeed(r.highestSpeed)}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </CardContent>
              </Card>

              <div className="grid gap-6 xl:grid-cols-2">
                <Card>
                  <CardHeader>
                    <CardTitle>Vehicles per {size}</CardTitle>
                    <CardDescription>Stacked by lane</CardDescription>
                  </CardHeader>
                  <CardContent>
                    <StackedBars buckets={buckets} names={names} of="arrivals" label={`Vehicles per ${size}. The same data is in the table below.`} />
                  </CardContent>
                </Card>
                <Card>
                  <CardHeader>
                    <CardTitle>Violations per {size}</CardTitle>
                    <CardDescription>Stacked by lane</CardDescription>
                  </CardHeader>
                  <CardContent>
                    <StackedBars buckets={buckets} names={names} of="violations" label={`Violations per ${size}. The same data is in the table below.`} />
                  </CardContent>
                </Card>
              </div>

              <Card>
                <CardHeader className="flex-row items-center justify-between">
                  <CardTitle>Data</CardTitle>
                  <Button variant="outline" size="sm" onClick={() => download(buckets)}>
                    <Download aria-hidden /> Download CSV
                  </Button>
                </CardHeader>
                <CardContent>
                  <details>
                    <summary className="cursor-pointer text-sm font-medium">Show as a table (vehicles / violations)</summary>
                    <div className="mt-3 max-h-96 overflow-auto">
                      <table className="w-full min-w-[560px] text-sm">
                        <thead className="text-muted-foreground">
                          <tr className="border-b">
                            <th className="py-2 text-left font-medium">{size === "hour" ? "Hour" : "Day"}</th>
                            {LANE_IDS.map((id) => (
                              <th key={id} className="px-2 py-2 text-right font-medium">
                                {names[id]}
                              </th>
                            ))}
                          </tr>
                        </thead>
                        <tbody className="tabular-nums">
                          {buckets.map((b) => (
                            <tr key={b.start} className="border-b last:border-0">
                              <td className="py-1.5">{b.label}</td>
                              {LANE_IDS.map((id) => (
                                <td key={id} className="px-2 py-1.5 text-right">
                                  {b.arrivals[id] ?? "no records"} / {b.violations[id]}
                                </td>
                              ))}
                            </tr>
                          ))}
                        </tbody>
                      </table>
                    </div>
                  </details>
                </CardContent>
              </Card>
            </div>
          )
        }}
      </Loaded>
    </>
  )
}
