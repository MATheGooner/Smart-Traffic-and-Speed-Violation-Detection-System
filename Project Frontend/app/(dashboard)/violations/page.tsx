import type { Metadata } from "next"
import { ViolationsScreen } from "@/components/screens/violations-screen"

export const metadata: Metadata = { title: "Violations" }

export default function Page() {
  return <ViolationsScreen />
}
