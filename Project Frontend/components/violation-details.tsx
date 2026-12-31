"use client"

import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from "@/components/ui/dialog"
import { EvidenceImage } from "@/components/evidence-image"
import { formatDateTime, formatSpeed } from "@/lib/format"
import type { Violation } from "@/lib/types"

export function ViolationDetails({ violation, onClose }: { violation: Violation | null; onClose: () => void }) {
  return (
    <Dialog open={violation !== null} onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="max-h-[90dvh] max-w-2xl overflow-y-auto">
        {violation && (
          <>
            <DialogHeader>
              <DialogTitle>Violation in {violation.laneName}</DialogTitle>
              <DialogDescription>{violation.eventId ?? `Record ${violation.id}, from before event IDs`}</DialogDescription>
            </DialogHeader>
            {violation.images.length === 0 ? (
              <EvidenceImage alt="" className="h-40 w-full" />
            ) : (
              <div className="grid gap-3 sm:grid-cols-2">
                {violation.images.map((image) => (
                  <figure key={image.imageIndex}>
                    <a href={image.imageUrl} target="_blank" rel="noreferrer">
                      <EvidenceImage
                        url={image.imageUrl}
                        alt={`Photo ${image.imageIndex} of the violation in ${violation.laneName}`}
                        className="aspect-[4/3] w-full"
                      />
                    </a>
                    <figcaption className="mt-1 text-xs text-muted-foreground">
                      Photo {image.imageIndex}
                      {image.capturedAt && `, taken ${formatDateTime(image.capturedAt)}`}
                    </figcaption>
                  </figure>
                ))}
              </div>
            )}
            <dl className="grid grid-cols-[auto_1fr] gap-x-6 gap-y-2 text-sm">
              {[
                ["Measured speed", formatSpeed(violation.speed)],
                ["Speed limit", `${violation.speedLimit} km/h`],
                [
                  violation.violationTimeFromDevice ? "Time of violation" : "Time received (device clock was not set)",
                  formatDateTime(violation.violationTime),
                ],
                ["Received by server", formatDateTime(violation.receivedAt)],
                ["Vehicle number", violation.vehicleNumber ?? "Not recorded"],
              ].map(([label, value]) => (
                <div key={label} className="contents">
                  <dt className="text-muted-foreground">{label}</dt>
                  <dd className="font-medium">{value}</dd>
                </div>
              ))}
            </dl>
          </>
        )}
      </DialogContent>
    </Dialog>
  )
}
