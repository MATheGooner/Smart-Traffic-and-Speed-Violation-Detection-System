import * as React from "react"

import { cn } from "@/lib/utils"

type Props = React.HTMLAttributes<HTMLDivElement>

export function Card({ className, ...props }: Props) {
  return <div className={cn("min-w-0 rounded-lg border bg-card text-card-foreground shadow-sm", className)} {...props} />
}

export function CardHeader({ className, ...props }: Props) {
  return <div className={cn("flex flex-col gap-1 p-5 pb-3", className)} {...props} />
}

export function CardTitle({ className, children, ...props }: React.HTMLAttributes<HTMLHeadingElement>) {
  return (
    <h2 className={cn("text-base font-semibold tracking-tight", className)} {...props}>
      {children}
    </h2>
  )
}

export function CardDescription({ className, ...props }: Props) {
  return <div className={cn("text-sm text-muted-foreground", className)} {...props} />
}

export function CardContent({ className, ...props }: Props) {
  return <div className={cn("p-5 pt-0", className)} {...props} />
}
