// The rules of a night. Pure logic, shared by the game in the browser and by the server that checks its scores.

export const HOURS = 5;
export const DAY_MS = 86400000;
export const NIGHT_ONE = Date.UTC(2026, 11, 25);

export const KINDS = {
  walker: { hp: 3, speed: 0.85, bite: 14, points: 10 },
  runner: { hp: 2, speed: 2.4, bite: 12, points: 15 },
  crawler: { hp: 2, speed: 1.45, bite: 10, points: 15 },
  // stops halfway and screams; the others hurry while it does
  screamer: { hp: 2, speed: 0.95, bite: 12, points: 25 },
  brute: { hp: 11, speed: 0.72, bite: 30, points: 40 },
  // Dinesh Karki, patient zero, closes the night
  boss: { hp: 20, speed: 0.95, bite: 35, points: 100 },
};

// What Pi buys. Finishes change looks only. An antidote brings one fallen player back.
export const PRODUCTS = {
  antidote: { price: 1, name: 'Antidote', about: 'Brings one fallen pioneer back before dawn.' },
  ember: { price: 5, name: 'Ember finish', about: 'Cracked black steel, still hot inside.', finish: true },
  bone: { price: 5, name: 'Bone finish', about: 'Pale, worn and carved.', finish: true },
  midnight: { price: 5, name: 'Midnight finish', about: 'Deep blue, polished like glass.', finish: true },
};

export const FREE_FINISHES = {
  steel: { name: 'Steel finish', about: 'The one from the drawer.', streak: 0 },
  firstlight: { name: 'First Light finish', about: 'Gold. Survive seven nights in a row.', streak: 7 },
};
export const ANTIDOTE_EVERY = 3;

// The fallen choose from these, so nobody can write anything cruel over a stranger's head.
export const LAST_WORDS = [
  'I only opened the door.',
  'I counted three knocks.',
  'Tell them I nearly made it.',
  'I ran out of time to reload.',
  'It sounded like someone I knew.',
  'Leave a light on for me.',
  'I should have held still.',
  'Do not let me in.',
];

// Story people stand in when no real pioneer is on the list yet.
export const STORY_NAMES = ['Kamala', 'Suraj', 'Karki Sir', 'Bishnu', 'Anita', 'Old Tamang', 'Rekha', 'Dipesh'];

export const nightNumber = (now) => Math.floor((now - NIGHT_ONE) / DAY_MS) + 1;
export const nextNightAt = (now) => NIGHT_ONE + nightNumber(now) * DAY_MS;

// mulberry32: small, fast and the same on every phone
export function dice(seed) {
  let a = seed >>> 0;
  const roll = () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
  roll.pick = (list) => list[Math.floor(roll() * list.length)];
  roll.between = (low, high) => low + roll() * (high - low);
  return roll;
}

const COUNTS = [6, 9, 11, 13, 17];
export const WEATHER = ['fog', 'rain', 'clear', 'storm'];

// Everybody gets the same dead at the same moments on the same night.
export function buildNight(night) {
  const roll = dice(night * 7919 + 13);
  const hours = COUNTS.map((count, hour) => {
    const dead = [];
    for (let i = 0; i < count; i++) {
      const chance = roll();
      let kind = 'walker';
      if (hour >= 1 && chance > 0.72) kind = 'runner';
      if (hour >= 2 && chance < 0.2) kind = 'crawler';
      if (hour >= 1 && i === Math.floor(count * 0.55)) kind = 'screamer';
      if (hour >= 3 && i === Math.floor(count * 0.7)) kind = 'brute';
      if (hour === 4 && i === count - 1) kind = 'boss';
      dead.push({
        at: (i / count) * (19 + hour * 1.5) + roll.between(0, 1.2),
        kind,
        angle: roll.between(-1.02, 1.02),
        look: Math.floor(roll() * 1e6),
      });
    }
    return dead;
  });
  // the first two dead of all come straight on, so a new player sees them
  hours[0][0].angle = 0.05;
  hours[0][1].angle = -0.3;
  return { night, weather: roll.pick(WEATHER), hours };
}

// The living knock three times. The dead lose count, or stand there without breathing.
// This part belongs to one run, so nobody can post tonight's answers.
export function buildVisitors(seed) {
  const roll = dice(seed);
  const alive = [roll() < 0.5, roll() < 0.5, roll() < 0.5];
  if (alive.every((a) => a === alive[0])) {
    const flip = Math.floor(roll() * 3);
    alive[flip] = !alive[flip];
  }
  let met = 0;
  return alive.map((living) => {
    const look = Math.floor(roll() * 1e6);
    if (living) return { alive: true, knocks: 3, breath: true, look };
    met++;
    const miscounts = met === 1 || roll() < 0.4;
    return { alive: false, knocks: miscounts ? roll.pick([2, 4, 5]) : 3, breath: false, look };
  });
}
// a visitor comes after these hours; after hour 3 something is already inside
export const KNOCK_AFTER = [1, 2, 4];
export const QUIET_AFTER = 3;
export const GRENADES = 2;

export function scoreOf(result) {
  let score = 0;
  for (const kind in KINDS) score += (result.kills[kind] || 0) * KINDS[kind].points;
  return score + result.heads * 5 + result.knocks * 100 + result.hour * 50 + (result.survived ? 300 + result.health * 2 : 0);
}

// Could this result have come out of this night? Returns the reason if not.
export function whyImpossible(result, night, seconds) {
  const whole = (n, max) => Number.isInteger(n) && n >= 0 && n <= max;
  if (!result || typeof result !== 'object' || !result.kills || typeof result.kills !== 'object') return 'no result';
  if (!whole(result.hour, HOURS)) return 'hour';
  if (typeof result.survived !== 'boolean' || result.survived !== (result.hour === HOURS)) return 'survived';
  if (!whole(result.health, 100) || (result.survived && result.health === 0)) return 'health';
  if (!whole(result.knocks, KNOCK_AFTER.filter((after) => after <= result.hour).length)) return 'knocks';
  const reached = buildNight(night).hours.slice(0, result.hour + 1).flat();
  let kills = 0;
  for (const kind in KINDS) {
    // the living you kept out can come back as walkers
    const most = reached.filter((dead) => dead.kind === kind).length + (kind === 'walker' ? KNOCK_AFTER.length : 0);
    const count = result.kills[kind] || 0;
    if (!whole(count, most)) return 'kills';
    kills += count;
  }
  if (!whole(result.heads, kills)) return 'heads';
  if (seconds < result.hour * 15) return 'too fast';
  return null;
}
