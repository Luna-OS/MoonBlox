export interface Session {
  start: number;
  seen: number;
  warned: number;
}

export const SAME_SESSION_MS = 5 * 60000;

export function continueSession(session: Session | undefined, now: number): Session {
  if (session && now >= session.seen && now - session.seen <= SAME_SESSION_MS) return { ...session, seen: now };
  return { start: now, seen: now, warned: 0 };
}

export function minutesPlayed(session: Session, now: number): number {
  return Math.max(0, Math.floor((now - session.start) / 60000));
}

export function isDue(session: Session, now: number, every: number): boolean {
  return every > 0 && minutesPlayed(session, now) - session.warned >= every;
}

export function isQuiet(hour: number, from: number, to: number): boolean {
  if (from === to) return false;
  return from < to ? hour >= from && hour < to : hour >= from || hour < to;
}
