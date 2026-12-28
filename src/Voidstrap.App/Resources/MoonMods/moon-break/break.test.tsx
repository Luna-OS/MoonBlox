import { test, expect, mod } from 'voidstrap/testing';
import { continueSession, isDue, isQuiet, minutesPlayed } from './hooks/time';
import { duration, words } from './hooks/text';

const minute = 60000;

test('a short trip keeps the session and a long pause starts a new one', () => {
  const first = continueSession(undefined, 0);
  expect(first).toEqual({ start: 0, seen: 0, warned: 0 });
  const second = continueSession({ ...first, seen: 50 * minute }, 53 * minute);
  expect(second.start).toBe(0);
  expect(continueSession({ ...first, seen: 50 * minute }, 60 * minute).start).toBe(60 * minute);
  expect(continueSession({ ...first, seen: 50 * minute }, 10 * minute).start).toBe(10 * minute);
});

test('the reminder comes once per interval', () => {
  const session = { start: 0, seen: 0, warned: 0 };
  expect(isDue(session, 59 * minute, 60)).toBe(false);
  expect(isDue(session, 60 * minute, 60)).toBe(true);
  expect(isDue({ ...session, warned: 60 }, 90 * minute, 60)).toBe(false);
  expect(isDue({ ...session, warned: 60 }, 120 * minute, 60)).toBe(true);
  expect(isDue({ ...session, warned: 45 }, 60 * minute, 60)).toBe(false);
  expect(isDue({ ...session, warned: 45 }, 105 * minute, 60)).toBe(true);
  expect(minutesPlayed(session, 90 * minute)).toBe(90);
});

test('quiet hours work across midnight', () => {
  expect(isQuiet(23, 23, 6)).toBe(true);
  expect(isQuiet(2, 23, 6)).toBe(true);
  expect(isQuiet(6, 23, 6)).toBe(false);
  expect(isQuiet(12, 23, 6)).toBe(false);
  expect(isQuiet(13, 12, 14)).toBe(true);
  expect(isQuiet(5, 5, 5)).toBe(false);
});

test('times read like normal language', () => {
  const t = words({ app: { language: 'de' } } as never);
  expect(duration(t, 45)).toBe('45 Minuten');
  expect(duration(t, 60)).toBe('1 Stunde');
  expect(duration(t, 150)).toBe('2 Stunden und 30 Minuten');
});

test('settings are saved and shown again', () => {
  mod.emit('session.start', { source: 'startup' });
  mod.press(mod.renderPage('main'), 'every', 90);
  mod.press(mod.renderPage('main'), 'quiet', true);
  const page = JSON.stringify(mod.renderPage('main'));
  expect(page).toContain('"value":90');
  expect(page).not.toContain('"disabled":true');
});

test('the launch goes on while quiet hours are off', () => {
  const launch = mod.emit('roblox.launch', { mode: 'player', args: 'x' }) as { cancel?: boolean };
  expect(launch.cancel).not.toBe(true);
  mod.emit('game.join', { placeId: 1, universeId: 1, jobId: 'a' });
  mod.emit('game.leave', { placeId: 1, universeId: 1, jobId: 'a' });
});
