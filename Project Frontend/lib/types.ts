/** Shapes returned by the ASP.NET Core backend. All times are ISO 8601 in UTC. */

export const LANE_IDS = [1, 2, 3, 4] as const
/** Fixed in the Nano firmware. The website can only display it. */
export const SPEED_LIMIT_KMH = 20

export interface Lane {
  id: number
  name: string
  maxSpeed: number
  density: number
}

export interface ViolationImage {
  imageIndex: number
  imageUrl: string
  capturedAt: string | null
}

export interface Violation {
  id: number
  eventId: string | null
  laneId: number
  laneName: string
  vehicleNumber: string | null
  /** Null when no intact measurement reached the backend. */
  speed: number | null
  speedLimit: number
  violationTime: string
  /** False when violationTime is only the time of receipt. */
  violationTimeFromDevice: boolean
  receivedAt: string
  images: ViolationImage[]
}

export interface ViolationsPage {
  page: number
  pageSize: number
  total: number
  violations: Violation[]
}

export interface DensityRow {
  id: number
  laneId: number
  density: number
  arrivals: number | null
  priorityRank: number | null
  cycleId: string | null
  date: string
  dateFromDevice: boolean
}

export interface ControllerReport {
  bootId: number
  cycle: number
  phase: "green" | "yellow" | "all_red"
  phaseDurationMs: number
  activeLaneId: number | null
  nanoAOnline: boolean
  nanoBOnline: boolean
  rejectedMessages: number
  wifiRssi: number
  uptimeSeconds: number
  clockSynced: boolean
  lanes: {
    laneId: number
    priorityRank: number
    cycleCount: number
    pendingCount: number
    sensorAOk: boolean
    sensorBOk: boolean
  }[]
}

export interface CameraReport {
  laneId: number
  cameraReady: boolean
  sdReady: boolean
  clockSynced: boolean
  pendingUploads: number
  wifiRssi: number
  uptimeSeconds: number
}

export interface DeviceStatusResponse {
  serverTime: string
  devices: { deviceId: string; lastSeenAt: string | null; report: unknown }[]
}

export interface Report {
  from: string
  to: string
  traffic: { hourUtc: string; laneId: number; arrivals: number }[]
  violations: {
    hourUtc: string
    laneId: number
    violations: number
    measured: number
    averageSpeed: number | null
    highestSpeed: number | null
  }[]
}
