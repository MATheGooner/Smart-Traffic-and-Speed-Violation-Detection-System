/** A signed session cookie. Uses Web Crypto because the middleware has no Node crypto. */

export const SESSION_COOKIE = "traffic_session"
export const SESSION_SECONDS = 12 * 60 * 60

const encoder = new TextEncoder()

/** Null when the server is not configured, in which case nobody can sign in. */
export function sessionSecret(): string | null {
  const secret = process.env.SESSION_SECRET
  return secret && secret.length >= 32 ? secret : null
}

function hex(buffer: ArrayBuffer): string {
  return Array.from(new Uint8Array(buffer), (b) => b.toString(16).padStart(2, "0")).join("")
}

async function sign(text: string, secret: string): Promise<string> {
  const key = await crypto.subtle.importKey("raw", encoder.encode(secret), { name: "HMAC", hash: "SHA-256" }, false, [
    "sign",
  ])
  return hex(await crypto.subtle.sign("HMAC", key, encoder.encode(text)))
}

/** Compares without revealing, through timing, how much of a guess was right. */
export async function sameText(a: string, b: string): Promise<boolean> {
  const key = hex(crypto.getRandomValues(new Uint8Array(32)).buffer)
  const [x, y] = await Promise.all([sign(a, key), sign(b, key)])
  let difference = 0
  for (let i = 0; i < x.length; i++) difference |= x.charCodeAt(i) ^ y.charCodeAt(i)
  return difference === 0
}

export async function createSession(user: string, secret: string, now = Date.now()): Promise<string> {
  const body = `${encodeURIComponent(user)}.${Math.floor(now / 1000) + SESSION_SECONDS}`
  return `${body}.${await sign(body, secret)}`
}

/** Returns the user name, or null if the cookie is missing, altered or expired. */
export async function readSession(
  cookie: string | undefined,
  secret: string | null,
  now = Date.now(),
): Promise<string | null> {
  if (!cookie || !secret) return null
  const end = cookie.lastIndexOf(".")
  const body = cookie.slice(0, end)
  if (end < 0 || !(await sameText(cookie.slice(end + 1), await sign(body, secret)))) return null
  const split = body.lastIndexOf(".")
  if (!(Number(body.slice(split + 1)) > now / 1000)) return null
  return decodeURIComponent(body.slice(0, split))
}
