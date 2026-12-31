"use client"

import {
  Bar,
  BarChart,
  CartesianGrid,
  Legend,
  Line,
  LineChart,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from "recharts"
import type { Bucket } from "@/lib/reports"
import { LANE_IDS } from "@/lib/types"

/** Lane colours follow the lane everywhere, whatever its rank. */
const laneColor = (id: number) => `var(--lane-${id})`

const axis = { stroke: "var(--axis)", tick: { fontSize: 12, fill: "var(--axis)" }, tickLine: false, axisLine: false }
const tooltip = {
  contentStyle: {
    background: "hsl(var(--card))",
    border: "1px solid hsl(var(--border))",
    borderRadius: 8,
    fontSize: 13,
  },
  labelStyle: { color: "hsl(var(--foreground))", fontWeight: 600 },
  itemStyle: { color: "hsl(var(--foreground))" },
}
const legendText = (value: string) => <span className="text-xs text-muted-foreground">{value}</span>

interface Props {
  buckets: Bucket[]
  names: Record<number, string>
  label: string
}

/** Vehicles per bucket. A gap in a line means there are no records, not zero vehicles. */
export function TrafficLines({ buckets, names, label }: Props) {
  return (
    <div role="img" aria-label={label} className="h-72">
      <ResponsiveContainer width="100%" height="100%">
        <LineChart data={buckets} margin={{ top: 8, right: 12, left: -12 }}>
          <CartesianGrid vertical={false} stroke="var(--grid)" />
          <XAxis dataKey="label" minTickGap={48} {...axis} />
          <YAxis allowDecimals={false} {...axis} />
          <Tooltip {...tooltip} />
          <Legend formatter={legendText} iconType="plainline" />
          {LANE_IDS.map((id) => (
            <Line
              key={id}
              name={names[id]}
              dataKey={(b: Bucket) => b.arrivals[id]}
              stroke={laneColor(id)}
              strokeWidth={2}
              dot={{ r: 2, fill: laneColor(id) }}
              activeDot={{ r: 5 }}
              isAnimationActive={false}
            />
          ))}
        </LineChart>
      </ResponsiveContainer>
    </div>
  )
}

export function StackedBars({ buckets, names, label, of }: Props & { of: "arrivals" | "violations" }) {
  return (
    <div role="img" aria-label={label} className="h-72">
      <ResponsiveContainer width="100%" height="100%">
        <BarChart data={buckets} margin={{ top: 8, right: 12, left: -12 }} barCategoryGap="25%">
          <CartesianGrid vertical={false} stroke="var(--grid)" />
          <XAxis dataKey="label" minTickGap={48} {...axis} />
          <YAxis allowDecimals={false} {...axis} />
          <Tooltip {...tooltip} cursor={{ fill: "hsl(var(--muted))" }} />
          <Legend formatter={legendText} iconType="square" />
          {LANE_IDS.map((id) => (
            <Bar
              key={id}
              name={names[id]}
              dataKey={(b: Bucket) => b[of][id]}
              stackId="lanes"
              fill={laneColor(id)}
              stroke="hsl(var(--card))"
              strokeWidth={1}
              maxBarSize={28}
              isAnimationActive={false}
            />
          ))}
        </BarChart>
      </ResponsiveContainer>
    </div>
  )
}
