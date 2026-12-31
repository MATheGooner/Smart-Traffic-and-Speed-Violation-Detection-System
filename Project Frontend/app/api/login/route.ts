import { NextResponse } from "next/server"
import { createSession, sameText, SESSION_COOKIE, SESSION_SECONDS, sessionSecret } from "@/lib/session"

const MINIMUM_PASSWORD_LENGTH = 12

export async function POST(request: Request) {
  const user = process.env.DASHBOARD_USER
  const password = process.env.DASHBOARD_PASSWORD
  const secret = sessionSecret()
  if (!user || !password || password.length < MINIMUM_PASSWORD_LENGTH || !secret) {
    return NextResponse.json({ message: "Sign-in is not configured on the server." }, { status: 503 })
  }

  const body = await request.json().catch(() => null)
  const [userOk, passwordOk] = await Promise.all([
    sameText(String(body?.user ?? ""), user),
    sameText(String(body?.password ?? ""), password),
  ])
  if (!userOk || !passwordOk) {
    // Slows down guessing. It does not replace a strong password.
    await new Promise((resolve) => setTimeout(resolve, 1000))
    return NextResponse.json({ message: "The user name or password is wrong." }, { status: 401 })
  }

  const response = NextResponse.json({ user })
  response.cookies.set(SESSION_COOKIE, await createSession(user, secret), {
    httpOnly: true,
    sameSite: "strict",
    secure: new URL(request.url).protocol === "https:" || request.headers.get("x-forwarded-proto") === "https",
    path: "/",
    maxAge: SESSION_SECONDS,
  })
  return response
}
