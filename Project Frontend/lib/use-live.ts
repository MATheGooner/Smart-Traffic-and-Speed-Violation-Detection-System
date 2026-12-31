"use client"

import { useCallback, useEffect, useRef, useState } from "react"

export async function requestJson<T>(url: string, init?: RequestInit): Promise<T> {
  let response: Response
  try {
    response = await fetch(url, init)
  } catch {
    throw new Error("The website cannot be reached. Check your connection.")
  }
  if (response.status === 401) {
    window.location.assign("/login")
    throw new Error("Your session has ended.")
  }
  const body = await response.json().catch(() => null)
  if (!response.ok || body === null) throw new Error(body?.message || "The request failed.")
  return body as T
}

export interface Live<T> {
  /** The latest successful answer for this URL. It survives later failures. */
  data: T | null
  error: string | null
  loading: boolean
  /** When data arrived, by this browser's clock. */
  updatedAt: number | null
  reload: () => void
}

/**
 * Loads a URL and optionally keeps it up to date. Polling pauses while the tab is hidden.
 * While a changed URL loads, the previous answer stays available; if that load fails, it
 * is dropped, because it would answer a different question.
 */
export function useLive<T>(url: string, intervalMs = 0): Live<T> {
  const [state, setState] = useState<{ url: string; data: T | null; error: string | null; updatedAt: number | null }>({
    url,
    data: null,
    error: null,
    updatedAt: null,
  })
  const [loading, setLoading] = useState(true)
  const latest = useRef(0)

  /** Makes the answer to any request that is still running be ignored. */
  const abandon = useCallback(() => {
    latest.current++
  }, [])

  const load = useCallback(async () => {
    const id = ++latest.current
    setLoading(true)
    try {
      const data = await requestJson<T>(url)
      if (id === latest.current) setState({ url, data, error: null, updatedAt: Date.now() })
    } catch (e) {
      if (id !== latest.current) return
      const error = e instanceof Error ? e.message : "The request failed."
      setState((s) => (s.url === url ? { ...s, error } : { url, data: null, error, updatedAt: null }))
    } finally {
      if (id === latest.current) setLoading(false)
    }
  }, [url])

  useEffect(() => {
    load()
    const refresh = () => {
      if (document.visibilityState === "visible") load()
    }
    const timer = intervalMs > 0 ? setInterval(refresh, intervalMs) : undefined
    if (intervalMs > 0) document.addEventListener("visibilitychange", refresh)
    return () => {
      abandon()
      clearInterval(timer)
      document.removeEventListener("visibilitychange", refresh)
    }
  }, [load, abandon, intervalMs])

  return { data: state.data, error: state.error, updatedAt: state.updatedAt, loading, reload: load }
}

/** The current time, or null before the first render in the browser. */
export function useNow(intervalMs = 1000): number | null {
  const [now, setNow] = useState<number | null>(null)
  useEffect(() => {
    setNow(Date.now())
    const timer = setInterval(() => setNow(Date.now()), intervalMs)
    return () => clearInterval(timer)
  }, [intervalMs])
  return now
}
