import type { CameraReport, ControllerReport, DeviceStatusResponse, Lane } from "@/lib/types"
import { LANE_IDS } from "@/lib/types"

/** The controller reports at every light change, so at least every 10 seconds. */
export const CONTROLLER_STALE_MS = 30_000
/** The cameras report every 60 seconds. */
export const CAMERA_STALE_MS = 150_000

export type Light = "green" | "yellow" | "red" | "unknown"
export type Health = "online" | "problem" | "offline" | "never"

export interface LaneView {
  id: number
  name: string
  light: Light
  rank: number | null
  cycleCount: number | null
  pendingCount: number | null
  /** Problems the devices report themselves. */
  problems: string[]
}

export interface DeviceView {
  id: string
  name: string
  health: Health
  detail: string
  ageMs: number | null
}

export interface SystemView {
  controllerOnline: boolean
  controllerAgeMs: number | null
  /** Only set while the controller is online. */
  controller: ControllerReport | null
  lanes: LaneView[]
  devices: DeviceView[]
}

/**
 * Turns the last device reports into what may be shown as current. A report's age is
 * measured with the server's clock, so a wrong clock on this computer cannot hide it.
 */
export function describeSystem(
  status: DeviceStatusResponse | null,
  fetchedAt: number | null,
  now: number,
  lanes: Lane[] | null,
): SystemView {
  const device = (id: string) => status?.devices.find((d) => d.deviceId === id)
  const ageOf = (id: string) => {
    const seen = device(id)?.lastSeenAt
    if (!seen || !status || fetchedAt === null) return null
    return Date.parse(status.serverTime) - Date.parse(seen) + Math.max(0, now - fetchedAt)
  }

  const controllerAgeMs = ageOf("controller")
  const controllerOnline = controllerAgeMs !== null && controllerAgeMs <= CONTROLLER_STALE_MS
  const controller = controllerOnline ? (device("controller")!.report as ControllerReport) : null

  const devices: DeviceView[] = [
    {
      id: "controller",
      name: "Central ESP32",
      health: controllerAgeMs === null ? "never" : controllerOnline ? "online" : "offline",
      detail: controller ? `Cycle ${controller.cycle}, Wi-Fi ${controller.wifiRssi} dBm` : "",
      ageMs: controllerAgeMs,
    },
    // The Nanos have no network. The controller tells whether it still hears them.
    ...(["A", "B"] as const).map((x): DeviceView => {
      const online = controller ? (x === "A" ? controller.nanoAOnline : controller.nanoBOnline) : null
      return {
        id: `nano-${x}`,
        name: `Arduino Nano ${x} (lanes ${x === "A" ? "1 and 2" : "3 and 4"})`,
        health: online === null ? (controllerAgeMs === null ? "never" : "offline") : online ? "online" : "offline",
        detail: online === null ? "Unknown while the central ESP32 is not reporting" : "",
        ageMs: null,
      }
    }),
    ...LANE_IDS.map((id): DeviceView => {
      const ageMs = ageOf(`camera-${id}`)
      const base = { id: `camera-${id}`, name: `Camera, lane ${id}`, ageMs }
      if (ageMs === null) return { ...base, health: "never", detail: "" }
      if (ageMs > CAMERA_STALE_MS) return { ...base, health: "offline", detail: "" }
      const report = device(`camera-${id}`)!.report as CameraReport
      const problems = [
        !report.cameraReady && "camera not working",
        !report.sdReady && "SD card not working",
        report.pendingUploads > 0 && `${report.pendingUploads} photos waiting to upload`,
      ].filter(Boolean)
      return {
        ...base,
        health: report.cameraReady && report.sdReady ? "online" : "problem",
        detail: problems.join(", "),
      }
    }),
  ]

  return {
    controllerOnline,
    controllerAgeMs,
    controller,
    devices,
    lanes: LANE_IDS.map((id) => {
      const live = controller?.lanes.find((l) => l.laneId === id)
      const nanoOnline = controller ? (id <= 2 ? controller.nanoAOnline : controller.nanoBOnline) : true
      let light: Light = "unknown"
      if (controller) light = controller.activeLaneId === id && controller.phase !== "all_red" ? controller.phase : "red"
      return {
        id,
        name: lanes?.find((l) => l.id === id)?.name ?? `Lane ${id}`,
        light,
        rank: live?.priorityRank ?? null,
        cycleCount: live?.cycleCount ?? null,
        pendingCount: live?.pendingCount ?? null,
        problems: !nanoOnline
          ? [`Nano ${id <= 2 ? "A" : "B"} is not responding, so counts are not updating`]
          : [
              live && !live.sensorAOk && "Sensor A gives no readings",
              live && !live.sensorBOk && "Sensor B gives no readings",
            ].filter((x): x is string => Boolean(x)),
      }
    }),
  }
}
