import { WifiOff } from "lucide-react"
import { formatAge } from "@/lib/format"
import type { SystemView } from "@/lib/system"

/** Says why the live values are missing, instead of showing old ones as current. */
export function ControllerNotice({ system }: { system: SystemView }) {
  if (system.controllerOnline) return null
  return (
    <div role="status" className="flex items-start gap-3 rounded-md border border-warning/50 p-3 text-sm">
      <WifiOff className="mt-0.5 h-4 w-4 shrink-0 text-warning" aria-hidden />
      <p>
        <span className="font-medium">The current signal state is unknown.</span>{" "}
        {system.controllerAgeMs === null
          ? "The central ESP32 has never reported to this backend."
          : `The central ESP32 last reported ${formatAge(system.controllerAgeMs)}.`}
      </p>
    </div>
  )
}
