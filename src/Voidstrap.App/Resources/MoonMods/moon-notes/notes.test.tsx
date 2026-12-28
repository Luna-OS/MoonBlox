import { test, expect, mod } from 'voidstrap/testing';
import { asText, GENERAL, openCount, readName, rememberGame, visibleEntries, type Entry, type Game } from './hooks/data';

const entry = (id: string, change: Partial<Entry> = {}): Entry => ({ id, game: 'a', kind: 'todo', text: id, done: false, at: 1, ...change });
const page = () => mod.renderPage('main');
const text = () => JSON.stringify(page());
const settle = async () => {
  for (let turn = 0; turn < 20; turn++) await null;
};

test('finished entries are hidden or come last', () => {
  const list = [entry('old', { done: true, at: 9 }), entry('one', { at: 1 }), entry('two', { at: 2 }), entry('other', { game: 'b' })];
  expect(visibleEntries(list, 'a', false).map(item => item.id)).toEqual(['two', 'one']);
  expect(visibleEntries(list, 'a', true).map(item => item.id)).toEqual(['two', 'one', 'old']);
  expect(openCount(list, 'a')).toBe(2);
  expect(openCount([entry('note', { kind: 'note' })], 'a')).toBe(0);
});

test('old games without entries make room, games with entries stay', () => {
  let games: Game[] = [];
  for (let index = 0; index < 80; index++) games = rememberGame(games, [entry('x', { game: '0' })], { id: String(index), name: 'Game ' + index, at: index });
  expect(games.length).toBe(60);
  expect(games[0].id).toBe('79');
  expect(games.some(game => game.id === '0')).toBe(true);
});

test('the text lists every kind once', () => {
  const names = { note: 'Notes', code: 'Codes', todo: 'Tasks', bug: 'Bugs' };
  expect(asText([entry('fix', { kind: 'bug' }), entry('go', { done: true })], names)).toBe('Tasks\n[x] go\n\nBugs\n[ ] fix');
});

test('the game name comes from the right game', () => {
  expect(readName('{"data":[{"id":1,"name":"One"},{"id":2,"name":" Two "}]}', 2)).toBe('Two');
  expect(readName('{"data":[]}', 2)).toBe('');
  expect(readName('<html>', 2)).toBe('');
});

test('entries can be written, finished, deleted and restored', () => {
  mod.emit('session.start', { source: 'startup' });
  expect(text()).toContain('Nothing open here.');
  mod.press(page(), 'new-game', 'My test game');
  mod.press(page(), 'add-game');
  expect(text()).toContain('My test game');
  mod.press(page(), 'kind', 'bug');
  mod.press(page(), 'draft', 'The door does not open');
  mod.press(page(), 'save');
  expect(text()).toContain('The door does not open');
  expect(text()).toContain('My test game (1)');
  const id = /"done-([^"]+)"/.exec(text())![1];
  mod.press(page(), 'done-' + id);
  expect(text()).not.toContain('The door does not open');
  mod.press(page(), 'show-done', true);
  expect(text()).toContain('The door does not open');
  mod.press(page(), 'delete-' + id);
  expect(text()).not.toContain('The door does not open');
  mod.press(page(), 'undo');
  expect(text()).toContain('The door does not open');
  mod.press(page(), 'remove-game');
  expect(text()).not.toContain('My test game');
  expect(text()).toContain('"selected":"' + GENERAL + '"');
});

test('joining a game adds it to the list', async () => {
  mod.emit('game.join', { placeId: 1818, universeId: 13058, jobId: 'a' });
  await settle();
  expect(text()).toContain('Game 1818');
});
