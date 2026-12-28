import type { Engine, Register } from 'voidstrap';
import { continueSession, isDue, isQuiet, minutesPlayed, type Session } from './time';
import { duration, words } from './text';

const defaults = { remind: true, every: 60, quiet: false, from: 23, to: 6 };
const tested = atom('tested', false);

const settings = ($: Engine) => ({ ...defaults, ...(($.store.get('settings') as Partial<typeof defaults>) ?? {}) });
const session = ($: Engine) => $.store.get('session') as unknown as Session | undefined;
const keep = ($: Engine, value: Session) => $.store.set('session', { ...value });

function remind($: Engine) {
  const active = session($);
  if (!active) return;
  const now = $.clock.now();
  const wish = settings($);
  const next = { ...active, seen: now };
  if (wish.remind && isDue(active, now, wish.every)) {
    const played = minutesPlayed(active, now);
    next.warned = played;
    const t = words($);
    $.ui.toast(t.toastTitle, t.toast(duration(t, played)));
  }
  keep($, next);
}

export const register: Register = (on) => {
  let timer = 0;

  on('session.start', ($, e, next) => {
    $.modpages.add({ id: 'main', title: words($).title, icon: 'DrinkCoffee24' });
    return next(e);
  });

  on('game.join', ($, e, next) => {
    keep($, continueSession(session($), $.clock.now()));
    if (timer) $.clock.cancel(timer);
    timer = $.clock.every(30000, () => remind($));
    return next(e);
  });

  on('game.leave', ($, e, next) => {
    if (timer) $.clock.cancel(timer);
    timer = 0;
    const active = session($);
    if (active) keep($, { ...active, seen: $.clock.now() });
    return next(e);
  });

  on('roblox.launch', { mode: 'player' }, ($, e, next) => {
    const wish = settings($);
    const now = new Date($.clock.now());
    if (!wish.quiet || !isQuiet(now.getHours(), wish.from, wish.to)) return next(e);
    const t = words($);
    const time = String(now.getHours()).padStart(2, '0') + ':' + String(now.getMinutes()).padStart(2, '0');
    return $.ui.confirm(t.ask(time), t.askTitle) ? next(e) : { ...e, cancel: true };
  });

  on('ui.render', { component: 'Page', requestId: 'main' }, ($) => {
    const { Box, Card, Text, Toggle, Slider, Select, Button, Grid } = $.ui.resolve();
    const t = words($);
    const wish = settings($);
    const set = (name: string) => (value: unknown) => {
      $.store.set('settings', { ...settings($), [name]: value as never });
      $.ui.refresh();
    };
    const hours = Array.from({ length: 24 }, (_, hour) => ({ value: String(hour), label: String(hour).padStart(2, '0') + ':00' }));
    return (
      <Box gap={10}>
        <Text text={t.title} bold={true} size={22} />
        <Text text={t.intro} dim={true} />
        <Card title={t.remindTitle}>
          <Toggle key="remind" label={t.remind} checked={wish.remind} onChange={set('remind')} />
          <Text text={t.every} />
          <Slider key="every" value={wish.every} min={15} max={240} step={15} disabled={!wish.remind} onChange={set('every')} />
          <Text text={t.remindHint} dim={true} wrap={true} />
          <Button key="test" label={t.test} icon="Alert24" horizontalAlignment="left" onPress={() => {
            $.ui.toast(t.toastTitle, t.toast(duration(t, wish.every)));
            update($, tested, () => true);
          }} />
          <Text text={t.testSent} dim={true} wrap={true} visible={read($, tested)} />
        </Card>
        <Card title={t.quietTitle}>
          <Toggle key="quiet" label={t.quiet} checked={wish.quiet} onChange={set('quiet')} />
          <Grid columns={['Auto', 'Auto', 'Auto', 'Auto', '*']} gap={8}>
            <Text text={t.from} verticalAlignment="center" />
            <Select key="from" selected={String(wish.from)} options={hours} disabled={!wish.quiet} onChange={value => set('from')(Number(value))} />
            <Text text={t.to} verticalAlignment="center" />
            <Select key="to" selected={String(wish.to)} options={hours} disabled={!wish.quiet} onChange={value => set('to')(Number(value))} />
          </Grid>
          <Text text={t.quietHint} dim={true} wrap={true} />
        </Card>
      </Box>
    );
  });
};
