import { CheckCircle2, CircleDashed, CircleX, TriangleAlert } from "lucide-react"
import { formatAge } from "@/lib/format"
import type { DeviceView, Health } from "@/lib/system"

const HEALTH: Record<Health, { label: string; icon: typeof CheckCircle2; color: string }> = {
  online: { label: "Online", icon: CheckCircle2, color: "text-good" },
  problem: { label: "Problem", icon: TriangleAlert, color: "text-warning" },
  offline: { label: "Offline", icon: CircleX, color: "text-destructive" },
  never: { label: "Never reported", icon: CircleDashed, color: "text-muted-foreground" },
}

export function DeviceList({ devices }: { devices: DeviceView[] }) {
  return (
    <ul className="divide-y">
      {devices.map((device) => {
        const { label, icon: Icon, color } = HEALTH[device.health]
        const details = [device.detail, device.ageMs !== null && `Last report ${formatAge(device.ageMs)}`].filter(Boolean)
        return (
          <li key={device.id} className="flex items-start justify-between gap-3 py-2.5 text-sm">
            <div className="min-w-0">
              <p className="font-medium">{device.name}</p>
              {details.length > 0 && <p className="text-xs text-muted-foreground">{details.join(". ")}</p>}
            </div>
            <span className={`flex shrink-0 items-center gap-1.5 ${color}`}>
              <Icon className="h-4 w-4" aria-hidden />
              {label}
            </span>
          </li>
        )
      })}
    </ul>
  )
}
