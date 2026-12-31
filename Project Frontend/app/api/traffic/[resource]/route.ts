import { NextResponse, type NextRequest } from "next/server"

/**
 * The browser talks to this route and this route talks to the backend, so that the
 * backend's key stays on the server. Only the operations below are reachable.
 */
const READ: Record<string, string> = {
  lanes: "Lane/GetAllLanes",
  violations: "Violation/GetAllViolations",
  density: "TrafficDensity/GetAllTrafficDensitys",
  devices: "Device/Status",
  reports: "Reports/Summary",
}
const UPDATE: Record<string, string> = { lanes: "Lane/UpdateLane" }

export const dynamic = "force-dynamic"

async function forward(target: string | undefined, init: RequestInit, query = "") {
  if (!target) return NextResponse.json({ message: "Not found." }, { status: 404 })
  const { BACKEND_URL, BACKEND_API_KEY } = process.env
  if (!BACKEND_URL || !BACKEND_API_KEY) {
    return NextResponse.json({ message: "The website is not connected to a backend yet." }, { status: 503 })
  }
  try {
    const response = await fetch(`${BACKEND_URL.replace(/\/$/, "")}/TrafficControlSystem/${target}${query}`, {
      ...init,
      headers: { "Content-Type": "application/json", "X-Api-Key": BACKEND_API_KEY },
      cache: "no-store",
      signal: AbortSignal.timeout(8000),
    })
    if (response.status === 401 || response.status === 403) {
      return NextResponse.json({ message: "The backend refused the website's key." }, { status: 502 })
    }
    const body = await response.json().catch(() => null)
    if (body === null) {
      return NextResponse.json({ message: "The backend sent an unreadable answer." }, { status: 502 })
    }
    if (!response.ok) {
      return NextResponse.json(
        { message: body.message || body.title || "The backend reported an error." },
        { status: response.status },
      )
    }
    return NextResponse.json(body)
  } catch {
    return NextResponse.json({ message: "The backend cannot be reached." }, { status: 502 })
  }
}

interface Context {
  params: { resource: string }
}

export function GET(request: NextRequest, { params }: Context) {
  return forward(READ[params.resource], {}, request.nextUrl.search)
}

export async function PUT(request: NextRequest, { params }: Context) {
  return forward(UPDATE[params.resource], { method: "PUT", body: await request.text() })
}
