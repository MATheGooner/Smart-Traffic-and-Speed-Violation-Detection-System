"use client"

import { useEffect, useState } from "react"

const FIVE_MINUTES = 300_000
const DAY = 86_400_000

function range(days: number) {
  // Rounded up, so that the URL changes every five minutes and not at every render.
  const to = Math.ceil(Date.now() / FIVE_MINUTES) * FIVE_MINUTES
  return { from: new Date(to - days * DAY).toISOString(), to: new Date(to).toISOString() }
}

/** The last so many days up to now. It moves forward while the page stays open. */
export function useDayRange(days: number) {
  const [current, setCurrent] = useState(() => range(days))
  useEffect(() => {
    setCurrent(range(days))
    const timer = setInterval(() => setCurrent(range(days)), FIVE_MINUTES)
    return () => clearInterval(timer)
  }, [days])
  return current
}
