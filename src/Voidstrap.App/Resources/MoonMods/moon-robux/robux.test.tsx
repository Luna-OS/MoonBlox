import { test, expect, mod } from 'voidstrap/testing';
import { earnings, fairShare, moneyFor, parseCount, parseMoney, priceFor } from './hooks/math';

test('the seller share is rounded down', () => {
  expect(earnings(100, 70)).toBe(70);
  expect(earnings(5, 70)).toBe(3);
  expect(earnings(100, 30)).toBe(30);
});

test('the needed price always covers the wanted amount', () => {
  for (const share of [30, 70, 90]) {
    for (let wanted = 1; wanted <= 300; wanted++) {
      const price = priceFor(wanted, share);
      expect(earnings(price, share) >= wanted).toBe(true);
      expect(earnings(price - 1, share) < wanted).toBe(true);
    }
  }
  expect(priceFor(100, 0)).toBe(0);
});

test('typed numbers are read in both notations', () => {
  expect(parseCount('1.000 Robux')).toBe(1000);
  expect(parseCount('abc')).toBe(0);
  expect(parseCount('250', 100)).toBe(100);
  expect(parseMoney('9,99 €')).toBe(9.99);
  expect(parseMoney('1.234,50')).toBe(1234.5);
  expect(parseMoney('1,234')).toBe(1234);
  expect(parseMoney('')).toBe(0);
});

test('money needs a package', () => {
  expect(moneyFor(100, 0, 10)).toBeNull();
  expect(moneyFor(100, 1000, 10)).toBe(1);
  expect(fairShare(70, 3)).toBe(23);
});

test('typing a price changes the result', () => {
  mod.emit('session.start', { source: 'startup' });
  expect(JSON.stringify(mod.renderPage('main'))).toContain('70 Robux');
  mod.press(mod.renderPage('main'), 'price', '2000');
  expect(JSON.stringify(mod.renderPage('main'))).toContain('1,400 Robux');
  mod.press(mod.renderPage('main'), 'place', 'market');
  expect(JSON.stringify(mod.renderPage('main'))).toContain('600 Robux');
});
