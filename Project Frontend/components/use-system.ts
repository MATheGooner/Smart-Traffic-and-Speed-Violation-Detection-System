"use client"

import type { DeviceStatusResponse, Lane } from "@/lib/types"
import { LANE_IDS } from "@/lib/types"
import { describeSystem } from "@/lib/system"
import { useLive, useNow } from "@/lib/use-live"

export function useLaneNames() {
  const live = useLive<{ lanes: Lane[] }>("/api/traffic/lanes")
  const names: Record<number, string> = Object.fromEntries(
    LANE_IDS.map((id) => [id, live.data?.lanes.find((l) => l.id === id)?.name ?? `Lane ${id}`]),
  )
  return { live, names }
}

/** The live state of the installation, refreshed every 4 seconds. */
export function useSystem() {
  const { live: lanes, names } = useLaneNames()
  const status = useLive<DeviceStatusResponse>("/api/traffic/devices", 4000)
  const now = useNow() ?? status.updatedAt ?? 0
  return { status, names, system: describeSystem(status.data, status.updatedAt, now, lanes.data?.lanes ?? null) }
}
