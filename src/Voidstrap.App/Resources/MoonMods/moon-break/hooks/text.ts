import type { Engine } from 'voidstrap';

const en = {
  title: 'Break reminder',
  intro: 'A small nudge while you play, so an hour does not turn into five.',
  remindTitle: 'Reminder while playing',
  remind: 'Remind me to take a break',
  every: 'After how many minutes?',
  remindHint: 'It appears on the screen while a game is open and comes back after the same time. A short trip to another game keeps counting.',
  quietTitle: 'Late at night',
  quiet: 'Ask before Roblox starts',
  from: 'From',
  to: 'Until',
  quietHint: 'You can always start anyway, it is only a question.',
  test: 'Show a test reminder',
  toastTitle: 'Time for a short break',
  toast: (time: string) => 'You have been playing for ' + time + '. Stretch, drink something, look away for a moment.',
  askTitle: 'It is getting late',
  ask: (time: string) => 'It is ' + time + '. Do you really want to play now?',
  minutes: (count: number) => count + (count === 1 ? ' minute' : ' minutes'),
  hours: (count: number) => count + (count === 1 ? ' hour' : ' hours'),
  join: ' and ',
  testSent: 'Sent. While no game is open it only lands in your inbox, the bell at the bottom left.',
};

const de: typeof en = {
  title: 'Pausen-Erinnerung',
  intro: 'Ein kleiner Stups beim Spielen, damit aus einer Stunde nicht fünf werden.',
  remindTitle: 'Erinnerung beim Spielen',
  remind: 'Erinnere mich an eine Pause',
  every: 'Nach wie vielen Minuten?',
  remindHint: 'Sie erscheint auf dem Bildschirm, während ein Spiel offen ist, und kommt nach derselben Zeit wieder. Ein kurzer Wechsel in ein anderes Spiel zählt weiter.',
  quietTitle: 'Spät am Abend',
  quiet: 'Frag mich, bevor Roblox startet',
  from: 'Von',
  to: 'Bis',
  quietHint: 'Du kannst trotzdem immer starten, es ist nur eine Frage.',
  test: 'Test-Erinnerung zeigen',
  toastTitle: 'Zeit für eine kurze Pause',
  toast: (time: string) => 'Du spielst schon seit ' + time + '. Streck dich, trink was, schau kurz woanders hin.',
  askTitle: 'Es ist schon spät',
  ask: (time: string) => 'Es ist ' + time + ' Uhr. Willst du jetzt wirklich noch spielen?',
  minutes: (count: number) => count + (count === 1 ? ' Minute' : ' Minuten'),
  hours: (count: number) => count + (count === 1 ? ' Stunde' : ' Stunden'),
  join: ' und ',
  testSent: 'Gesendet. Solange kein Spiel offen ist, landet sie nur im Postfach, der Glocke unten links.',
};

export const words = ($: Engine) => ($.app.language === 'de' ? de : en);

export function duration(t: typeof en, minutes: number): string {
  const hours = Math.floor(minutes / 60);
  const rest = minutes % 60;
  if (hours === 0) return t.minutes(rest);
  return t.hours(hours) + (rest > 0 ? t.join + t.minutes(rest) : '');
}
