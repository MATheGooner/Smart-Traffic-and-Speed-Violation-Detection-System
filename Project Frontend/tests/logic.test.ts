// @vitest-environment node
import { afterEach, describe, expect, it, vi } from "vitest"
import { NextRequest } from "next/server"
import { GET, PUT } from "@/app/api/traffic/[resource]/route"
import { POST as login } from "@/app/api/login/route"
import { formatAge, formatSpeed } from "@/lib/format"
import { bucketReport, groupCycles, toCsv, totals } from "@/lib/reports"
import { createSession, readSession, SESSION_SECONDS } from "@/lib/session"
import { describeSystem } from "@/lib/system"
import type { ControllerReport, DeviceStatusResponse, Report } from "@/lib/types"
import { middleware } from "@/middleware"

const SECRET = "s".repeat(32)

afterEach(() => {
  vi.unstubAllEnvs()
  vi.unstubAllGlobals()
})

describe("session", () => {
  it("accepts its own cookie and nothing else", async () => {
    const cookie = await createSession("op.erator", SECRET, 0)
    expect(await readSession(cookie, SECRET, 1000)).toBe("op.erator")
    expect(await readSession(cookie, "x".repeat(32), 1000)).toBeNull()
    expect(await readSession(cookie.replace("op", "xx"), SECRET, 1000)).toBeNull()
    expect(await readSession(cookie, SECRET, SESSION_SECONDS * 1000 + 1)).toBeNull()
    expect(await readSession(undefined, SECRET)).toBeNull()
    expect(await readSession(cookie, null)).toBeNull()
    expect(await readSession("rubbish", SECRET)).toBeNull()
  })

  it("guards pages and API routes", async () => {
    vi.stubEnv("SESSION_SECRET", SECRET)
    const page = await middleware(new NextRequest("http://site.test/violations"))
    expect(page.headers.get("location")).toBe("http://site.test/login")
    expect((await middleware(new NextRequest("http://site.test/api/traffic/lanes"))).status).toBe(401)
    const cookie = `traffic_session=${await createSession("op", SECRET)}`
    const allowed = await middleware(new NextRequest("http://site.test/api/traffic/lanes", { headers: { cookie } }))
    expect(allowed.headers.get("x-middleware-next")).toBe("1")
  })

  const attempt = (user: string, password: string) =>
    login(new Request("https://site.test/api/login", { method: "POST", body: JSON.stringify({ user, password }) }))

  it("signs in only with the configured credentials", async () => {
    expect((await attempt("", "")).status).toBe(503)
    vi.stubEnv("SESSION_SECRET", SECRET)
    vi.stubEnv("DASHBOARD_USER", "op")
    vi.stubEnv("DASHBOARD_PASSWORD", "too short")
    expect((await attempt("op", "too short")).status).toBe(503)
    vi.stubEnv("DASHBOARD_PASSWORD", "a long test password")
    expect((await attempt("op", "wrong")).status).toBe(401)
    const ok = await attempt("op", "a long test password")
    expect(ok.status).toBe(200)
    expect(ok.headers.get("set-cookie")).toMatch(/HttpOnly/i)
    expect(ok.headers.get("set-cookie")).toMatch(/Secure/i)
  })
})

describe("backend route", () => {
  const get = (resource: string, query = "") =>
    GET(new NextRequest(`http://site.test/api/traffic/${resource}${query}`), { params: { resource } })
  const connect = () => {
    vi.stubEnv("BACKEND_URL", "http://backend.test/")
    vi.stubEnv("BACKEND_API_KEY", "secret-key")
  }

  it("reports honestly when it is not configured, unreachable or refused", async () => {
    expect((await get("lanes")).status).toBe(503)
    connect()
    vi.stubGlobal("fetch", vi.fn().mockRejectedValue(new Error("secret-key http://backend.test")))
    const down = await get("violations")
    expect(down.status).toBe(502)
    expect(await down.text()).not.toMatch(/secret-key|backend\.test/)
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response("{}", { status: 401 })))
    expect((await get("violations")).status).toBe(502)
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response("<html>")))
    expect((await get("violations")).status).toBe(502)
  })

  it("passes the query and the key on, and reaches nothing else", async () => {
    connect()
    const fetch = vi.fn().mockImplementation(async () => new Response('{"total":0,"violations":[]}'))
    vi.stubGlobal("fetch", fetch)
    expect(await (await get("violations", "?laneId=2")).json()).toEqual({ total: 0, violations: [] })
    expect(fetch.mock.calls[0][0]).toBe("http://backend.test/TrafficControlSystem/Violation/GetAllViolations?laneId=2")
    expect(fetch.mock.calls[0][1].headers["X-Api-Key"]).toBe("secret-key")
    expect((await get("../../etc")).status).toBe(404)
    const put = new NextRequest("http://site.test/api/traffic/violations", { method: "PUT", body: "{}" })
    expect((await PUT(put, { params: { resource: "violations" } })).status).toBe(404)
    expect(fetch).toHaveBeenCalledTimes(1)
  })
})

describe("live system state", () => {
  const T = Date.parse("2026-05-01T10:00:00Z")
  const controller: ControllerReport = {
    bootId: 1, cycle: 9, phase: "green", phaseDurationMs: 10000, activeLaneId: 3, nanoAOnline: true, nanoBOnline: false,
    rejectedMessages: 0, wifiRssi: -60, uptimeSeconds: 5, clockSynced: true,
    lanes: [1, 2, 3, 4].map((laneId) => ({
      laneId, priorityRank: laneId, cycleCount: 5, pendingCount: 1, sensorAOk: laneId !== 1, sensorBOk: true,
    })),
  }
  const status = (secondsAgo: number): DeviceStatusResponse => ({
    serverTime: new Date(T).toISOString(),
    devices: [{ deviceId: "controller", lastSeenAt: new Date(T - secondsAgo * 1000).toISOString(), report: controller }],
  })

  it("shows the reported signal while the report is fresh", () => {
    // The browser clock (0) is far from the server clock, and that must not matter.
    const view = describeSystem(status(2), 0, 0, null)
    expect(view.lanes.map((l) => l.light)).toEqual(["red", "red", "green", "red"])
    expect(view.lanes[0].problems).toEqual(["Sensor A gives no readings"])
    expect(view.lanes[3].problems[0]).toMatch(/Nano B is not responding/)
    expect(view.devices.find((d) => d.id === "nano-B")?.health).toBe("offline")
    expect(view.devices.find((d) => d.id === "camera-1")?.health).toBe("never")
  })

  it("never shows an old report as current", () => {
    for (const view of [describeSystem(status(31), 0, 0, null), describeSystem(status(2), 0, 60_000, null)]) {
      expect(view.controllerOnline).toBe(false)
      expect(view.lanes.every((l) => l.light === "unknown" && l.rank === null && l.pendingCount === null)).toBe(true)
    }
  })

  it("shows all lanes red between phases, and unknown without data", () => {
    const s = status(1)
    s.devices[0].report = { ...controller, phase: "all_red", activeLaneId: null }
    expect(describeSystem(s, 0, 0, null).lanes.every((l) => l.light === "red")).toBe(true)
    expect(describeSystem(null, null, 0, null).lanes.every((l) => l.light === "unknown")).toBe(true)
  })
})

describe("reports", () => {
  const hour = (d: number, h: number) => new Date(2026, 4, d, h).toISOString()
  const report: Report = {
    from: hour(1, 0),
    to: hour(3, 0),
    traffic: [
      { hourUtc: hour(1, 10), laneId: 1, arrivals: 5 },
      { hourUtc: hour(1, 11), laneId: 1, arrivals: 7 },
      { hourUtc: hour(2, 10), laneId: 1, arrivals: 100 },
    ],
    violations: [
      { hourUtc: hour(1, 10), laneId: 1, violations: 3, measured: 2, averageSpeed: 30, highestSpeed: 35 },
      { hourUtc: hour(2, 10), laneId: 2, violations: 1, measured: 1, averageSpeed: 24, highestSpeed: 24 },
    ],
  }

  it("keeps the same hour of different days apart, and missing records apart from zero", () => {
    const hours = bucketReport(report, "hour")
    expect(hours).toHaveLength(48)
    expect(hours[10].arrivals[1]).toBe(5)
    expect(hours[34].arrivals[1]).toBe(100)
    expect(hours[12].arrivals[1]).toBeNull()
    const days = bucketReport(report, "day")
    expect(days.map((d) => d.arrivals[1])).toEqual([12, 100])
    expect(toCsv(days).split("\r\n")).toHaveLength(3)
  })

  it("weights averages by the number of measurements", () => {
    expect(totals(report)).toEqual({ arrivals: 112, violations: 4, measured: 3, averageSpeed: 28, highestSpeed: 35 })
    expect(totals(report, 4)).toEqual({ arrivals: null, violations: 0, measured: 0, averageSpeed: null, highestSpeed: null })
  })

  it("joins cycles and leaves out records without cycle data", () => {
    const row = { id: 1, density: 9, date: hour(1, 1), dateFromDevice: true }
    const cycles = groupCycles([
      { ...row, laneId: 1, arrivals: 4, priorityRank: 2, cycleId: "C1" },
      { ...row, laneId: 2, arrivals: 6, priorityRank: 1, cycleId: "C1" },
      { ...row, laneId: 2, arrivals: null, priorityRank: null, cycleId: null },
    ])
    expect(cycles).toHaveLength(1)
    expect(cycles[0].lanes[2]).toEqual({ arrivals: 6, rank: 1 })
  })
})

it("formats missing speeds and ages plainly", () => {
  expect(formatSpeed(null)).toBe("Not measured")
  expect(formatSpeed(27.35)).toMatch(/^27\.[34] km\/h$/)
  expect(formatAge(90_000)).toBe("1 min ago")
})
