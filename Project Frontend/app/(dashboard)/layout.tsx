import { cookies } from "next/headers"
import { AppShell } from "@/components/app-shell"
import { readSession, SESSION_COOKIE, sessionSecret } from "@/lib/session"

export default async function DashboardLayout({ children }: { children: React.ReactNode }) {
  const user = await readSession(cookies().get(SESSION_COOKIE)?.value, sessionSecret())
  return <AppShell user={user ?? ""}>{children}</AppShell>
}
