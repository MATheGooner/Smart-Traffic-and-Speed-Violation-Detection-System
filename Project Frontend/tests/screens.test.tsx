import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react"
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest"
import { OverviewScreen } from "@/components/screens/overview-screen"
import { ReportsScreen } from "@/components/screens/reports-screen"
import { SettingsScreen } from "@/components/screens/settings-screen"
import { NO_FILTERS, ViolationsScreen, violationsUrl } from "@/components/screens/violations-screen"

const lanes = [1, 2, 3, 4].map((id) => ({ id, name: id === 2 ? "Market Road" : `Lane ${id}`, maxSpeed: 20, density: 1 }))
const violation = {
  id: 7, eventId: "L2-C00001-00001", laneId: 2, laneName: "Market Road", vehicleNumber: null, speed: 27.35, speedLimit: 20,
  violationTime: "2026-05-01T10:00:00Z", violationTimeFromDevice: true, receivedAt: "2026-05-01T10:00:09Z",
  images: [{ imageIndex: 1, imageUrl: "https://images.test/1.jpg", capturedAt: null }],
}
const EMPTY: Record<string, unknown> = {
  lanes: { lanes },
  devices: { serverTime: "2026-05-01T10:00:00Z", devices: [] },
  violations: { page: 1, pageSize: 20, total: 0, violations: [] },
  reports: { from: "2026-05-01T00:00:00Z", to: "2026-05-02T00:00:00Z", traffic: [], violations: [] },
}

let answers: Record<string, unknown>
let requests: { url: string; init?: RequestInit }[]

beforeEach(() => {
  answers = { ...EMPTY }
  requests = []
  vi.stubGlobal("matchMedia", () => ({ matches: false, addListener() {}, removeListener() {} }))
  vi.stubGlobal("ResizeObserver", class { observe() {} unobserve() {} disconnect() {} })
  vi.stubGlobal("fetch", async (url: string, init?: RequestInit) => {
    requests.push({ url, init })
    const answer = answers[url.split("?")[0].split("/").pop()!]
    return answer instanceof Error
      ? new Response(JSON.stringify({ message: answer.message }), { status: 502 })
      : new Response(JSON.stringify(answer))
  })
})
afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

describe("violations", () => {
  it("shows an empty state, and no invented records", async () => {
    render(<ViolationsScreen />)
    expect(await screen.findByText("No violations recorded")).toBeTruthy()
    expect(screen.queryByText(/km\/h$/, { selector: "li *" })).toBeNull()
  })

  it("shows an error with a retry, and recovers", async () => {
    answers.violations = new Error("The backend cannot be reached.")
    render(<ViolationsScreen />)
    expect((await screen.findByRole("alert")).textContent).toContain("The backend cannot be reached.")
    expect(screen.queryByRole("listitem")).toBeNull()
    answers.violations = { page: 1, pageSize: 20, total: 1, violations: [violation] }
    fireEvent.click(screen.getByText("Try again"))
    expect(await screen.findByText(/27\.[34] km\/h/)).toBeTruthy()
    expect(screen.queryByRole("alert")).toBeNull()
  })

  it("shows real details, and pages and filters on the server", async () => {
    answers.violations = { page: 1, pageSize: 20, total: 45, violations: [violation] }
    render(<ViolationsScreen />)
    fireEvent.click(await screen.findByRole("button", { name: /27\.[34] km\/h/ }))
    expect(await screen.findByText("Violation in Market Road")).toBeTruthy()
    expect(screen.getByText("Not recorded")).toBeTruthy()
    fireEvent.keyDown(screen.getByRole("dialog"), { key: "Escape" })
    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull())

    fireEvent.click(screen.getByRole("button", { name: /Next/ }))
    await waitFor(() => expect(requests.at(-1)!.url).toContain("page=2"))
    fireEvent.change(screen.getByLabelText("Lane"), { target: { value: "2" } })
    await waitFor(() => expect(requests.at(-1)!.url).toMatch(/page=1&.*laneId=2/))
  })

  it("builds ranges that neither overlap nor cut off the last day", () => {
    const query = (f: object) => new URL(violationsUrl({ ...NO_FILTERS, ...f }, 1), "http://x").searchParams
    expect(query({ speed: "25-30" }).get("minSpeed")).toBe("25")
    expect(query({ speed: "25-30" }).get("maxSpeed")).toBe("30")
    expect(query({ speed: "40-" }).get("maxSpeed")).toBeNull()
    const day = query({ from: "2026-05-01", to: "2026-05-01" })
    expect(Date.parse(day.get("to")!) - Date.parse(day.get("from")!)).toBe(86_400_000)
    expect(query({ sort: "speed-asc" }).get("ascending")).toBe("true")
  })
})

describe("overview", () => {
  it("says that the state is unknown when no device has reported", async () => {
    render(<OverviewScreen />)
    expect(await screen.findByText(/has never reported/)).toBeTruthy()
    expect(screen.getAllByText("Unknown").length).toBeGreaterThanOrEqual(4)
    expect(screen.getAllByText("Never reported")).toHaveLength(7)
    expect(await screen.findByText("No traffic recorded in the last 24 hours")).toBeTruthy()
  })
})

describe("reports", () => {
  it("shows no figures without records", async () => {
    render(<ReportsScreen />)
    expect(await screen.findByText("No records in this period")).toBeTruthy()
    expect(screen.queryByRole("table")).toBeNull()
  })
})

describe("settings", () => {
  it("says saved only after the server confirmed it", async () => {
    render(<SettingsScreen />)
    const input = await screen.findByLabelText("Name of lane 1")
    const form = input.closest("form")!
    fireEvent.change(input, { target: { value: "North" } })

    answers.lanes = new Error("Database is down.")
    fireEvent.submit(form)
    expect(await screen.findByText(/Not saved\. Database is down\./)).toBeTruthy()
    expect(screen.queryByText("Saved")).toBeNull()

    answers.lanes = { lanes }
    fireEvent.submit(form)
    expect(await screen.findByText("Saved")).toBeTruthy()
    const put = requests.filter((r) => r.init?.method === "PUT").at(-1)!
    expect(JSON.parse(String(put.init!.body))).toMatchObject({ id: 1, name: "North", maxSpeed: 20 })
  })
})
