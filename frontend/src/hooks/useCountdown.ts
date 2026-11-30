import { useEffect, useState } from 'react'

/** Segundos que faltam até `targetIso`. O relógio só corre enquanto `active` for true. */
export function useCountdown(targetIso: string | undefined, active: boolean): number {
  const [now, setNow] = useState(() => Date.now())

  useEffect(() => {
    if (!active) return
    const timer = window.setInterval(() => setNow(Date.now()), 1000)
    return () => window.clearInterval(timer)
  }, [active])

  if (!targetIso) return 0
  return Math.max(0, (new Date(targetIso).getTime() - now) / 1000)
}
