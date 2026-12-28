export type Kind = 'note' | 'code' | 'todo' | 'bug';

export interface Game {
  id: string;
  name: string;
  at: number;
}

export interface Entry {
  id: string;
  game: string;
  kind: Kind;
  text: string;
  done: boolean;
  at: number;
}

export const GENERAL = 'general';
export const KINDS: Kind[] = ['note', 'code', 'todo', 'bug'];
const MAX_GAMES = 60;
const MAX_TEXT = 4000;

export const cleanText = (text: unknown) => String(text ?? '').trim().slice(0, MAX_TEXT);

export function rememberGame(games: Game[], entries: Entry[], game: Game): Game[] {
  const sorted = [game, ...games.filter(other => other.id !== game.id)].sort((a, b) => b.at - a.at);
  const used = new Set(entries.map(entry => entry.game));
  let free = MAX_GAMES - sorted.filter(other => used.has(other.id)).length;
  return sorted.filter(other => used.has(other.id) || free-- > 0);
}

export function visibleEntries(entries: Entry[], game: string, showDone: boolean): Entry[] {
  return entries
    .filter(entry => entry.game === game && (showDone || !entry.done))
    .sort((a, b) => Number(a.done) - Number(b.done) || b.at - a.at);
}

export function openCount(entries: Entry[], game: string): number {
  return entries.filter(entry => entry.game === game && !entry.done && entry.kind !== 'note').length;
}

export function asText(entries: Entry[], names: Record<Kind, string>): string {
  return KINDS.map(kind => {
    const lines = entries.filter(entry => entry.kind === kind).map(entry => (entry.done ? '[x] ' : '[ ] ') + entry.text);
    return lines.length > 0 ? names[kind] + '\n' + lines.join('\n') : '';
  })
    .filter(Boolean)
    .join('\n\n');
}

export function readName(text: string, id: number): string {
  try {
    const found = (JSON.parse(text)?.data ?? []).find((item: { id?: number }) => item?.id === id);
    return cleanText(found?.name).slice(0, 100);
  } catch {
    return '';
  }
}
