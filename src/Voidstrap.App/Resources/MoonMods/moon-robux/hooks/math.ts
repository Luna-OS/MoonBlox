export function parseCount(text: unknown, max = 1000000000): number {
  const digits = String(text ?? '').replace(/[^0-9]/g, '').slice(0, 12);
  return digits ? Math.min(Number(digits), max) : 0;
}

export function parseMoney(text: unknown): number {
  const clean = String(text ?? '').replace(/[^0-9.,]/g, '');
  const cents = /[.,]([0-9]{1,2})$/.exec(clean);
  const whole = (cents ? clean.slice(0, cents.index) : clean).replace(/[.,]/g, '');
  const value = Number((whole || '0') + '.' + (cents ? cents[1] : '0'));
  return Number.isFinite(value) ? value : 0;
}

export function earnings(price: number, share: number): number {
  return Math.floor((price * share) / 100);
}

export function priceFor(wanted: number, share: number): number {
  return share > 0 ? Math.ceil((wanted * 100) / share) : 0;
}

export function fairShare(total: number, people: number): number {
  return Math.floor(total / people);
}

export function moneyFor(robux: number, packRobux: number, packPrice: number): number | null {
  return packRobux > 0 && packPrice > 0 ? (robux / packRobux) * packPrice : null;
}
