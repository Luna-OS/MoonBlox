import type { Register } from 'voidstrap';
import { earnings, fairShare, parseCount, parseMoney, priceFor, moneyFor } from './math';
import { words } from './text';

const fields = atom('fields', { price: '100', wanted: '100', people: '1', place: 'game', custom: '70', packRobux: '', packPrice: '' });

export const register: Register = (on) => {
  on('session.start', ($, e, next) => {
    const saved = $.store.get('fields') as Record<string, string> | undefined;
    if (saved) update($, fields, now => ({ ...now, ...saved }));
    $.modpages.add({ id: 'main', title: words($).title, icon: 'Calculator24' });
    return next(e);
  });

  on('ui.render', { component: 'Page', requestId: 'main' }, ($) => {
    const { Box, Card, Grid, Text, TextInput, Select, InfoBar } = $.ui.resolve();
    const t = words($);
    const now = read($, fields);
    const set = (name: string) => (value: string) => {
      update($, fields, old => ({ ...old, [name]: value }));
      $.store.set('fields', read($, fields));
    };
    const share = now.place === 'game' ? 70 : now.place === 'market' ? 30 : parseCount(now.custom, 100);
    const price = parseCount(now.price);
    const wanted = parseCount(now.wanted);
    const people = Math.max(1, parseCount(now.people, 1000));
    const gets = earnings(price, share);
    const needed = priceFor(wanted, share);
    const cost = moneyFor(price, parseCount(now.packRobux), parseMoney(now.packPrice));
    const robux = (value: number) => t.group(value) + ' Robux';
    return (
      <Box gap={10}>
        <Text text={t.title} bold={true} size={22} />
        <Text text={t.intro} dim={true} />
        <Card title={t.shareTitle}>
          <Select
            key="place"
            selected={now.place}
            options={[{ value: 'game', label: t.shareGame }, { value: 'market', label: t.shareMarket }, { value: 'custom', label: t.shareCustom }]}
            onChange={set('place')}
          />
          <Box visible={now.place === 'custom'}>
            <Text text={t.customShare} />
            <TextInput key="custom" value={now.custom} placeholder="70" onChange={set('custom')} />
          </Box>
        </Card>
        <Grid columns={2} gap={10}>
          <Card title={t.sellTitle}>
            <Text text={t.price} />
            <TextInput key="price" value={now.price} placeholder="100" onChange={set('price')} />
            <Text text={robux(gets)} bold={true} size={24} />
            <Text text={t.fee(robux(price - gets))} dim={true} wrap={true} />
          </Card>
          <Card title={t.wantTitle}>
            <Text text={t.wanted} />
            <TextInput key="wanted" value={now.wanted} placeholder="100" onChange={set('wanted')} />
            <Text text={share > 0 ? robux(needed) : t.never} bold={true} size={24} />
            <Text text={t.neededHint} dim={true} wrap={true} />
          </Card>
          <Card title={t.teamTitle}>
            <Text text={t.people} />
            <TextInput key="people" value={now.people} placeholder="1" onChange={set('people')} />
            <Text text={robux(fairShare(gets, people))} bold={true} size={24} />
            <Text text={t.teamHint(robux(gets - fairShare(gets, people) * people))} dim={true} wrap={true} />
          </Card>
          <Card title={t.moneyTitle}>
            <Text text={t.pack} />
            <Grid columns={2} gap={8}>
              <TextInput key="packRobux" value={now.packRobux} placeholder={t.packRobux} onChange={set('packRobux')} />
              <TextInput key="packPrice" value={now.packPrice} placeholder={t.packPrice} onChange={set('packPrice')} />
            </Grid>
            <Text text={cost === null ? '…' : cost.toFixed(2).replace('.', t.point)} bold={true} size={24} />
            <Text text={cost === null ? t.moneyEmpty : t.moneyHint(robux(price))} dim={true} wrap={true} />
          </Card>
        </Grid>
        <InfoBar severity="info" title={t.noteTitle} message={t.note} />
      </Box>
    );
  });
};
