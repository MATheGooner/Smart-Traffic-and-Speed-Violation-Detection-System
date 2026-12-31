"use client"

import { useState } from "react"
import { TrafficCone } from "lucide-react"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"

export default function LoginPage() {
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  async function signIn(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const form = new FormData(event.currentTarget)
    setBusy(true)
    setError(null)
    try {
      const response = await fetch("/api/login", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ user: form.get("user"), password: form.get("password") }),
      })
      if (response.ok) {
        window.location.assign("/")
        return
      }
      setError((await response.json().catch(() => null))?.message ?? "Sign-in failed.")
    } catch {
      setError("The website cannot be reached. Check your connection.")
    }
    setBusy(false)
  }

  return (
    <main className="flex min-h-dvh items-center justify-center p-4">
      <form onSubmit={signIn} className="w-full max-w-sm space-y-5 rounded-lg border bg-card p-6 shadow-sm">
        <div className="space-y-2">
          <TrafficCone className="h-8 w-8 text-primary" aria-hidden />
          <h1 className="text-xl font-semibold tracking-tight">Traffic Control</h1>
          <p className="text-sm text-muted-foreground">Sign in to see the lanes and violations.</p>
        </div>
        <div className="space-y-2">
          <Label htmlFor="user">User name</Label>
          <Input id="user" name="user" autoComplete="username" required autoFocus />
        </div>
        <div className="space-y-2">
          <Label htmlFor="password">Password</Label>
          <Input id="password" name="password" type="password" autoComplete="current-password" required />
        </div>
        {error && (
          <p role="alert" className="text-sm text-destructive">
            {error}
          </p>
        )}
        <Button type="submit" className="w-full" disabled={busy}>
          {busy ? "Signing in…" : "Sign in"}
        </Button>
      </form>
    </main>
  )
}
