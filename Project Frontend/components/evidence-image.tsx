"use client"

import Image from "next/image"
import { useState } from "react"
import { ImageOff } from "lucide-react"
import { cn } from "@/lib/utils"

/** A photo, or a plain statement that there is none. Never a stand-in picture. */
export function EvidenceImage({ url, alt, className }: { url?: string; alt: string; className?: string }) {
  const [failedUrl, setFailedUrl] = useState<string | null>(null)
  if (!url || failedUrl === url) {
    return (
      <span
        className={cn(
          "flex flex-col items-center justify-center gap-0.5 rounded-md bg-muted p-1 text-center text-[11px] leading-tight text-muted-foreground",
          className,
        )}
      >
        <ImageOff className="h-4 w-4 shrink-0" aria-hidden />
        {url ? "Photo unavailable" : "No photo"}
      </span>
    )
  }
  return (
    <Image
      src={url}
      alt={alt}
      width={800}
      height={600}
      unoptimized
      onError={() => setFailedUrl(url)}
      className={cn("rounded-md bg-muted object-cover", className)}
    />
  )
}
