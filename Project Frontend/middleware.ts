import { NextResponse, type NextRequest } from "next/server"
import { readSession, SESSION_COOKIE, sessionSecret } from "@/lib/session"

/** Everything needs a session except the sign-in page and its API. */
export async function middleware(request: NextRequest) {
  const user = await readSession(request.cookies.get(SESSION_COOKIE)?.value, sessionSecret())
  if (user) return NextResponse.next()
  if (request.nextUrl.pathname.startsWith("/api/")) {
    return NextResponse.json({ message: "Please sign in." }, { status: 401 })
  }
  return NextResponse.redirect(new URL("/login", request.url))
}

export const config = {
  matcher: ["/((?!login$|api/login$|_next/static|_next/image|icon.svg).*)"],
}
