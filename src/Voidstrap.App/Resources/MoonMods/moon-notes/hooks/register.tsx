import type { Engine, Json, Register } from 'voidstrap';
import { asText, cleanText, GENERAL, KINDS, openCount, readName, rememberGame, visibleEntries, type Entry, type Game, type Kind } from './data';
import { words } from './text';

const view = atom('view', { game: GENERAL, kind: 'note' as Kind, draft: '', newGame: '', showDone: false, turn: 0 });
const removed = atom<Entry | null>('removed', null);

const games = ($: Engine) => ($.store.get('games') ?? []) as unknown as Game[];
const entries = ($: Engine) => ($.store.get('entries') ?? []) as unknown as Entry[];
const saveGames = ($: Engine, value: Game[]) => $.store.set('games', value as unknown as Json);
const saveEntries = ($: Engine, value: Entry[]) => $.store.set('entries', value as unknown as Json);
const variants = { note: 'neutral', code: 'primary', todo: 'warning', bug: 'danger' } as const;

async function fetchName($: Engine, universeId: number): Promise<string> {
  try {
    const answer = await $.net.fetch('https://games.roblox.com/v1/games?universeIds=' + universeId);
    return answer.ok ? readName(answer.text, universeId) : '';
  } catch (error) {
    $.log('The game name could not be loaded: ' + error);
    return '';
  }
}

export const register: Register = (on) => {
  on('session.start', ($, e, next) => {
    $.modpages.add({ id: 'main', title: words($).title, icon: 'Notepad24' });
    return next(e);
  });

  on('game.join', async ($, e, next) => {
    if (e.universeId > 0) {
      const t = words($);
      const id = String(e.universeId);
      const known = games($).find(game => game.id === id);
      const name = (await fetchName($, e.universeId)) || known?.name || t.unknown(e.placeId || e.universeId);
      saveGames($, rememberGame(games($), entries($), { id, name, at: $.clock.now() }));
      const open = openCount(entries($), id);
      if (open > 0) $.ui.toast(name, t.joined(open));
    }
    return next(e);
  });

  on('page.navigate', ($, e, next) => {
    $.ui.refresh();
    return next(e);
  });

  on('ui.render', { component: 'Page', requestId: 'main' }, ($) => {
    const { Box, Card, Grid, Wrap, Text, TextInput, Select, Button, Badge, Toggle, Expander } = $.ui.resolve();
    const t = words($);
    const now = read($, view);
    const known = games($);
    const all = entries($);
    const game = known.some(item => item.id === now.game) ? now.game : GENERAL;
    const shown = visibleEntries(all, game, now.showDone);
    const set = (change: Partial<typeof now>) => update($, view, old => ({ ...old, ...change }));
    const change = (id: string, edit: (entry: Entry) => Entry) => {
      saveEntries($, entries($).map(entry => (entry.id === id ? edit(entry) : entry)));
      $.ui.refresh();
    };
    const label = (id: string, name: string) => {
      const open = openCount(all, id);
      return open > 0 ? name + ' (' + open + ')' : name;
    };
    const addGame = () => {
      const name = cleanText(read($, view).newGame).slice(0, 100);
      if (!name) return;
      const same = games($).find(item => item.name.toLowerCase() === name.toLowerCase());
      const id = same?.id ?? 'own-' + $.clock.now();
      if (!same) saveGames($, rememberGame(games($), entries($), { id, name, at: $.clock.now() }));
      set({ game: id, newGame: '', turn: read($, view).turn + 1 });
    };
    const removeGame = () => {
      const name = known.find(item => item.id === game)?.name ?? '';
      if (entries($).some(entry => entry.game === game) && !$.ui.confirm(t.removeAsk(name), t.title)) return;
      saveEntries($, entries($).filter(entry => entry.game !== game));
      saveGames($, games($).filter(item => item.id !== game));
      set({ game: GENERAL });
    };
    const addEntry = () => {
      const text = cleanText(read($, view).draft);
      if (!text) return;
      const at = $.clock.now();
      const id = at + '-' + entries($).length;
      saveEntries($, [{ id, game, kind: read($, view).kind, text, done: false, at }, ...entries($)]);
      set({ draft: '', turn: read($, view).turn + 1 });
    };
    const removeEntry = (entry: Entry) => {
      saveEntries($, entries($).filter(item => item.id !== entry.id));
      update($, removed, () => entry);
    };
    const undo = () => {
      const entry = read($, removed);
      if (entry) saveEntries($, [entry, ...entries($).filter(item => item.id !== entry.id)]);
      update($, removed, () => null);
    };
    return (
      <Box gap={10}>
        <Text text={t.title} bold={true} size={22} />
        <Text text={t.intro} dim={true} wrap={true} />
        <Card title={t.gameTitle}>
          <Grid columns={['*', 'Auto']} gap={8}>
            <Select
              key="game"
              selected={game}
              options={[{ value: GENERAL, label: label(GENERAL, t.general) }, ...known.map(item => ({ value: item.id, label: label(item.id, item.name) }))]}
              onChange={value => set({ game: value })}
            />
            <Button key="remove-game" label={t.removeGame} icon="Delete24" disabled={game === GENERAL} onPress={removeGame} />
            <Box key={'new-game-' + now.turn}>
              <TextInput key="new-game" value={now.newGame} placeholder={t.newGame} onChange={value => set({ newGame: value })} />
            </Box>
            <Button key="add-game" label={t.add} icon="Add24" onPress={addGame} />
          </Grid>
        </Card>
        <Card title={t.entryTitle}>
          <Select key="kind" selected={now.kind} options={KINDS.map(kind => ({ value: kind, label: t.kinds[kind] }))} onChange={value => set({ kind: value as Kind })} />
          <Box key={'draft-' + now.turn}>
            <TextInput key="draft" multiline={true} value={now.draft} placeholder={t.hint[now.kind]} onChange={value => set({ draft: value })} />
          </Box>
          <Button key="save" label={t.save} variant="primary" icon="Save24" horizontalAlignment="left" onPress={addEntry} />
        </Card>
        <Wrap gap={8}>
          <Toggle key="show-done" label={t.showDone} checked={now.showDone} onChange={value => set({ showDone: value })} />
          <Button key="undo" label={t.undo} icon="ArrowUndo24" visible={read($, removed) !== null} onPress={undo} />
        </Wrap>
        <Text text={t.empty} dim={true} visible={shown.length === 0} />
        {shown.map(entry => (
          <Card key={'card-' + entry.id} opacity={entry.done ? 0.6 : 1}>
            <Grid columns={['*', 'Auto', 'Auto']} gap={8}>
              <Box gap={6}>
                <Box direction="row" gap={8}>
                  <Badge text={t.kinds[entry.kind]} variant={variants[entry.kind]} />
                  <Text text={t.date(new Date(entry.at))} dim={true} size={12} />
                </Box>
                <Text text={entry.text} wrap={true} />
              </Box>
              <Button
                key={'done-' + entry.id}
                label={entry.done ? t.reopen : t.done}
                icon={entry.done ? 'ArrowUndo24' : 'Checkmark24'}
                verticalAlignment="top"
                onPress={() => change(entry.id, old => ({ ...old, done: !old.done }))}
              />
              <Button key={'delete-' + entry.id} icon="Delete24" tooltip={t.remove} verticalAlignment="top" onPress={() => removeEntry(entry)} />
            </Grid>
          </Card>
        ))}
        <Expander key="text" title={t.textTitle} expanded={false} visible={shown.length > 0}>
          <Text text={t.textHint} dim={true} wrap={true} />
          <TextInput key="as-text" multiline={true} readOnly={true} value={asText(shown, t.many)} />
        </Expander>
      </Box>
    );
  });
};
