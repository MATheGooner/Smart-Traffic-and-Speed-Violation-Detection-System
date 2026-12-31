"use client"

import Link from "next/link"
import { usePathname } from "next/navigation"
import { BarChart3, Camera, LayoutDashboard, LogOut, Rows3, Settings, TrafficCone } from "lucide-react"
import { Button } from "@/components/ui/button"
import { cn } from "@/lib/utils"

const PAGES = [
  { href: "/", label: "Overview", icon: LayoutDashboard },
  { href: "/lanes", label: "Lanes", icon: Rows3 },
  { href: "/violations", label: "Violations", icon: Camera },
  { href: "/reports", label: "Reports", icon: BarChart3 },
  { href: "/settings", label: "Settings", icon: Settings },
]

export async function signOut() {
  await fetch("/api/logout", { method: "POST" }).catch(() => null)
  window.location.assign("/login")
}

/** A sidebar on wide screens, and a header with bottom navigation on narrow ones. */
export function AppShell({ user, children }: { user: string; children: React.ReactNode }) {
  const path = usePathname()
  const brand = (
    <span className="flex items-center gap-2 font-semibold tracking-tight">
      <TrafficCone className="h-5 w-5 text-primary" aria-hidden />
      Traffic Control
    </span>
  )
  return (
    <div className="min-h-dvh lg:pl-60">
      <a
        href="#content"
        className="sr-only z-50 rounded-md bg-card px-3 py-2 focus:not-sr-only focus:fixed focus:left-3 focus:top-3"
      >
        Skip to content
      </a>

      <aside className="fixed inset-y-0 left-0 hidden w-60 flex-col border-r bg-card p-4 lg:flex">
        <div className="px-2 py-3">{brand}</div>
        <nav aria-label="Main" className="mt-4 flex flex-1 flex-col gap-1">
          {PAGES.map(({ href, label, icon: Icon }) => (
            <Link
              key={href}
              href={href}
              aria-current={path === href ? "page" : undefined}
              className={cn(
                "flex items-center gap-3 rounded-md px-3 py-2 text-sm font-medium transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring",
                path === href
                  ? "bg-accent text-accent-foreground"
                  : "text-muted-foreground hover:bg-accent hover:text-accent-foreground",
              )}
            >
              <Icon className="h-4 w-4" aria-hidden />
              {label}
            </Link>
          ))}
        </nav>
        <div className="flex items-center justify-between gap-2 border-t pt-3">
          <span className="truncate px-2 text-sm">{user}</span>
          <Button variant="ghost" size="icon" onClick={signOut} aria-label="Sign out" title="Sign out">
            <LogOut />
          </Button>
        </div>
      </aside>

      <header className="sticky top-0 z-20 flex h-14 items-center justify-between border-b bg-card px-4 lg:hidden">
        {brand}
        <Button variant="ghost" size="icon" onClick={signOut} aria-label="Sign out">
          <LogOut />
        </Button>
      </header>

      <main id="content" className="mx-auto max-w-7xl p-4 pb-24 sm:p-6 sm:pb-24 lg:p-8">
        {children}
      </main>

      <nav
        aria-label="Main"
        className="fixed inset-x-0 bottom-0 z-20 grid grid-cols-5 border-t bg-card pb-[env(safe-area-inset-bottom)] lg:hidden"
      >
        {PAGES.map(({ href, label, icon: Icon }) => (
          <Link
            key={href}
            href={href}
            aria-current={path === href ? "page" : undefined}
            className={cn(
              "flex h-16 flex-col items-center justify-center gap-1 text-[11px] font-medium focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-inset focus-visible:ring-ring",
              path === href ? "text-primary" : "text-muted-foreground",
            )}
          >
            <Icon className="h-5 w-5" aria-hidden />
            {label}
          </Link>
        ))}
      </nav>
    </div>
  )
}
