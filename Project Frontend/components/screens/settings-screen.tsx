"use client"

import { useEffect, useState } from "react"
import { useTheme } from "next-themes"
import { signOut } from "@/components/app-shell"
import { Loaded, PageHeader } from "@/components/states"
import { useLaneNames } from "@/components/use-system"
import { Button } from "@/components/ui/button"
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { NativeSelect } from "@/components/ui/native-select"
import { SPEED_LIMIT_KMH, type Lane } from "@/lib/types"
import { requestJson } from "@/lib/use-live"

function LaneNameForm({ lane, onSaved }: { lane: Lane; onSaved: () => void }) {
  const [name, setName] = useState(lane.name)
  const [state, setState] = useState<{ kind: "idle" | "saving" | "saved" | "failed"; text?: string }>({ kind: "idle" })
  const changed = name.trim() !== lane.name && name.trim() !== ""

  async function save(event: React.FormEvent) {
    event.preventDefault()
    setState({ kind: "saving" })
    try {
      await requestJson("/api/traffic/lanes", {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ ...lane, name: name.trim(), maxSpeed: SPEED_LIMIT_KMH }),
      })
      setState({ kind: "saved" })
      onSaved()
    } catch (e) {
      setState({ kind: "failed", text: e instanceof Error ? e.message : "The request failed." })
    }
  }

  return (
    <form onSubmit={save} className="space-y-1.5">
      <Label htmlFor={`lane-${lane.id}`}>Name of lane {lane.id}</Label>
      <div className="flex gap-2">
        <Input
          id={`lane-${lane.id}`}
          value={name}
          maxLength={60}
          onChange={(e) => {
            setName(e.target.value)
            setState({ kind: "idle" })
          }}
        />
        <Button type="submit" variant="outline" disabled={!changed || state.kind === "saving"}>
          {state.kind === "saving" ? "Saving…" : "Save"}
        </Button>
      </div>
      <p aria-live="polite" className="min-h-5 text-sm">
        {state.kind === "saved" && <span className="text-good">Saved</span>}
        {state.kind === "failed" && <span className="text-destructive">Not saved. {state.text}</span>}
      </p>
    </form>
  )
}

export function SettingsScreen() {
  const { live } = useLaneNames()
  const { theme, setTheme } = useTheme()
  const [mounted, setMounted] = useState(false)
  useEffect(() => setMounted(true), [])

  return (
    <>
      <PageHeader title="Settings" text="Lane names are shared. The theme applies to this browser only." />
      <div className="grid gap-6 lg:grid-cols-2">
        <Card>
          <CardHeader>
            <CardTitle>Lane names</CardTitle>
            <CardDescription>Shown throughout the dashboard.</CardDescription>
          </CardHeader>
          <CardContent>
            <Loaded live={live} height="h-64">
              {(data) => (
                <div className="space-y-2">
                  {data.lanes.map((lane) => (
                    <LaneNameForm key={lane.id} lane={lane} onSaved={live.reload} />
                  ))}
                </div>
              )}
            </Loaded>
          </CardContent>
        </Card>
        <div className="space-y-6">
          <Card>
            <CardHeader>
              <CardTitle>Speed limit</CardTitle>
              <CardDescription>
                The Arduino Nanos measure speed and apply the limit themselves. To change it, update the firmware.
              </CardDescription>
            </CardHeader>
            <CardContent>
              <p className="text-2xl font-semibold">{SPEED_LIMIT_KMH} km/h</p>
            </CardContent>
          </Card>
          <Card>
            <CardHeader>
              <CardTitle>Appearance</CardTitle>
            </CardHeader>
            <CardContent className="space-y-1.5">
              <Label htmlFor="theme">Theme</Label>
              <NativeSelect id="theme" value={mounted ? theme : "system"} onChange={(e) => setTheme(e.target.value)}>
                <option value="system">Same as this device</option>
                <option value="light">Light</option>
                <option value="dark">Dark</option>
              </NativeSelect>
            </CardContent>
          </Card>
          <Card>
            <CardHeader>
              <CardTitle>Account</CardTitle>
            </CardHeader>
            <CardContent>
              <Button variant="outline" onClick={signOut}>
                Sign out
              </Button>
            </CardContent>
          </Card>
        </div>
      </div>
    </>
  )
}
