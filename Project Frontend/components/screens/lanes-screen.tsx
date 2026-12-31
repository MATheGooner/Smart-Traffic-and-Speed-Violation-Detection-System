"use client"

import { ControllerNotice } from "@/components/controller-notice"
import { LaneGrid } from "@/components/lane-card"
import { EmptyState, Loaded, PageHeader } from "@/components/states"
import { useSystem } from "@/components/use-system"
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { formatDateTime } from "@/lib/format"
import { groupCycles } from "@/lib/reports"
import { LANE_IDS, type DensityRow } from "@/lib/types"
import { useLive } from "@/lib/use-live"

export function LanesScreen() {
  const { status, system, names } = useSystem()
  const history = useLive<{ trafficDensitys: DensityRow[] }>("/api/traffic/density?pageSize=60", 15_000)

  return (
    <>
      <PageHeader title="Lanes" text="Every lane gets one equal green each cycle. The busiest lane goes first." />
      <div className="space-y-6">
        <Loaded live={status} height="h-56">
          {() => (
            <div className="space-y-4">
              <ControllerNotice system={system} />
              <LaneGrid lanes={system.lanes} />
            </div>
          )}
        </Loaded>

        <Card>
          <CardHeader>
            <CardTitle>Recent cycles</CardTitle>
            <CardDescription>Vehicles that arrived before each cycle, and the order the lanes were served in.</CardDescription>
          </CardHeader>
          <CardContent>
            <Loaded live={history}>
              {(data) => {
                const cycles = groupCycles(data.trafficDensitys)
                if (cycles.length === 0) return <EmptyState title="No cycles recorded yet" />
                return (
                  <div className="overflow-x-auto">
                    <table className="w-full min-w-[560px] text-sm">
                      <thead className="text-left text-muted-foreground">
                        <tr className="border-b">
                          <th className="py-2 pr-4 font-medium">Cycle start</th>
                          {LANE_IDS.map((id) => (
                            <th key={id} className="px-2 py-2 text-right font-medium">
                              {names[id]}
                            </th>
                          ))}
                        </tr>
                      </thead>
                      <tbody className="tabular-nums">
                        {cycles.map((cycle) => (
                          <tr key={cycle.id} className="border-b last:border-0">
                            <td className="py-2 pr-4">
                              {formatDateTime(cycle.date)}
                              {!cycle.dateFromDevice && <span className="text-muted-foreground"> (received)</span>}
                            </td>
                            {LANE_IDS.map((id) => {
                              const lane = cycle.lanes[id]
                              return (
                                <td key={id} className="px-2 py-2 text-right">
                                  {lane ? (
                                    <>
                                      {lane.arrivals}
                                      <span className="ml-2 text-muted-foreground">#{lane.rank ?? "?"}</span>
                                    </>
                                  ) : (
                                    "–"
                                  )}
                                </td>
                              )
                            })}
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                )
              }}
            </Loaded>
          </CardContent>
        </Card>
      </div>
    </>
  )
}
